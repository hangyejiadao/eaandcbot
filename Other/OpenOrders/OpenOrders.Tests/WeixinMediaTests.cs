using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证微信图片与文件入站：协议解析、CDN 下载解密往返、多模态探针衔接和失败回复，不连接真实微信。</summary>
public sealed class WeixinMediaTests
{
    /// <summary>测试共用的十六字节媒体密钥，取值为一到十六。</summary>
    private static readonly byte[] AesKeyBytes = Enumerable.Range(1, 16).Select(value => (byte)value).ToArray();

    /// <summary>一张最小尺寸 PNG 测试图的原始字节，与附件管线支持的图片格式一致。</summary>
    private static readonly byte[] PngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8Xw8AAwMCAO+ip1sAAAAASUVORK5CYII=");

    /// <summary>消息中 aes_key 的协议编码：十六进制文本再 Base64。</summary>
    private static string AesKeyEncoded =>
        Convert.ToBase64String(Encoding.ASCII.GetBytes(Convert.ToHexString(AesKeyBytes).ToLowerInvariant()));

    /// <summary>按协议用 AES-128-ECB 加 PKCS7 加密已知明文，断言生产解密可还原，且三种密钥编码解析一致。</summary>
    [Fact]
    public void DecryptRoundTripAndKeyFormats()
    {
        byte[] plain = Encoding.UTF8.GetBytes("OpenOrders 微信媒体解密往返测试 12345");
        byte[] cipher = EncryptFixture(plain, AesKeyBytes);
        Assert.Equal(plain, WeixinMediaService.DecryptAesEcb(cipher, AesKeyBytes));
        string hex = Convert.ToHexString(AesKeyBytes).ToLowerInvariant();
        Assert.Equal(AesKeyBytes, WeixinMediaService.ParseAesKey(hex));
        Assert.Equal(AesKeyBytes, WeixinMediaService.ParseAesKey(Convert.ToBase64String(AesKeyBytes)));
        Assert.Equal(AesKeyBytes, WeixinMediaService.ParseAesKey(AesKeyEncoded));
        Assert.Throws<ArgumentException>(() =>
            WeixinMediaService.ParseAesKey(Convert.ToBase64String(new byte[8])));
        Assert.Equal(
            "https://novac2c.cdn.weixin.qq.com/c2c/download?encrypted_query_param=a%20b%26c",
            WeixinMediaService.BuildDownloadUrl(new WeixinMediaReference(2, null, "a b&c", "unused", null)));
    }

    /// <summary>图片与文件项的媒体字段按协议位置解析；缺字段时给出安全原因和仅含字段名的形状。</summary>
    [Fact]
    public void ParsesImageAndFileReferences()
    {
        var image = WeixinMediaService.ParseItem(Parse(
            """{"type":2,"image_item":{"media":{"encrypt_query_param":"p1","aes_key":"k1","encrypt_type":1}}}"""));
        Assert.NotNull(image.Reference);
        Assert.Equal(2, image.Reference.ItemType);
        Assert.Equal("p1", image.Reference.EncryptQueryParam);
        Assert.Equal("k1", image.Reference.AesKey);
        Assert.Null(image.Reference.FileName);
        var imageWithItemKey = WeixinMediaService.ParseItem(Parse(
            """{"type":2,"image_item":{"aeskey":"aabbcc","media":{"encrypt_query_param":"p2"}}}"""));
        Assert.NotNull(imageWithItemKey.Reference);
        Assert.Equal("aabbcc", imageWithItemKey.Reference.AesKey);
        var file = WeixinMediaService.ParseItem(Parse(
            """{"type":4,"file_item":{"file_name":"报表.pdf","len":"12345","media":{"encrypt_query_param":"p3","aes_key":"k3"}}}"""));
        Assert.NotNull(file.Reference);
        Assert.Equal("报表.pdf", file.Reference.FileName);
        Assert.Equal("p3", file.Reference.EncryptQueryParam);
        var text = WeixinMediaService.ParseItem(Parse("""{"type":1,"text_item":{"text":"你好"}}"""));
        Assert.Null(text.Reference);
        Assert.Null(text.Problem);
        var broken = WeixinMediaService.ParseItem(Parse("""{"type":2,"image_item":{}}"""));
        Assert.Null(broken.Reference);
        Assert.NotNull(broken.Problem);
        Assert.Contains("image_item", broken.Shape);
    }

    /// <summary>纯图片消息先探针确认多模态并落库，再下载解密暂存并随默认文字发给模型，上下文与去重记录齐全。</summary>
    /// <returns>图片全链路验证任务。</returns>
    [Fact]
    public async Task PureImageMessageIsProbedStagedAndSentToModel()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.CdnBytes = EncryptFixture(PngBytes, AesKeyBytes);
        fixture.Handler.Messages = [ImageMessage(11, AesKeyEncoded)];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        Assert.Equal(1, fixture.Handler.ProbeCalls);
        Assert.Equal(1, fixture.Handler.CdnCalls);
        Assert.Equal(1, fixture.Handler.ModelCalls);
        Assert.Contains("data:image/png;base64,", fixture.Handler.LastModelBody);
        Assert.Equal(1, fixture.Handler.SendCalls);
        Assert.Contains("中文回复", fixture.Handler.SentTexts.Single());
        var configuration = await fixture.Database.AiConfigurations
            .Include(item => item.ProviderModels).SingleAsync();
        var row = configuration.ProviderModels.Single(item => item.Name == "test-chat");
        Assert.True(row.Multimodal);
        Assert.NotNull(row.MultimodalCheckedUtc);
        Assert.Equal(1, await fixture.Database.AiMessageAttachments.CountAsync());
        Assert.Equal("replied", await fixture.Database.WeixinInboxMessages.Select(item => item.Status).SingleAsync());
        var conversation = await fixture.Database.WeixinConversations.AsNoTracking().SingleAsync();
        Assert.NotNull(conversation.ContextUpdatedUtc);
    }

    /// <summary>文字与图片同条到达时，模型收到用户原文和图片，回复仍只发一次。</summary>
    /// <returns>图文混合消息验证任务。</returns>
    [Fact]
    public async Task TextWithImageMessageKeepsUserText()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.CdnBytes = EncryptFixture(PngBytes, AesKeyBytes);
        fixture.Handler.Messages = [TextImageMessage(12, "看看这张图里有什么", AesKeyEncoded)];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        Assert.Equal(1, fixture.Handler.ModelCalls);
        Assert.Contains("看看这张图里有什么", fixture.Handler.LastModelBody);
        Assert.Contains("data:image/png;base64,", fixture.Handler.LastModelBody);
        Assert.Equal(1, fixture.Handler.SendCalls);
    }

    /// <summary>探针确认不支持时不下载附件、不调用对话，直接在微信说明并把判定落库。</summary>
    /// <returns>不支持多模态时的回复验证任务。</returns>
    [Fact]
    public async Task UnsupportedModelRepliesHintWithoutFeedingAttachment()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.ProbeUnsupported = true;
        fixture.Handler.CdnBytes = EncryptFixture(PngBytes, AesKeyBytes);
        fixture.Handler.Messages = [ImageMessage(13, AesKeyEncoded)];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        Assert.Equal(1, fixture.Handler.ProbeCalls);
        Assert.Equal(1, fixture.Handler.ProbeConfirmationCalls);
        Assert.Equal(0, fixture.Handler.CdnCalls);
        Assert.Equal(0, fixture.Handler.ModelCalls);
        Assert.Equal(1, fixture.Handler.SendCalls);
        Assert.Contains("不支持", fixture.Handler.SentTexts.Single());
        var configuration = await fixture.Database.AiConfigurations
            .Include(item => item.ProviderModels).SingleAsync();
        var row = configuration.ProviderModels.Single(item => item.Name == "test-chat");
        Assert.False(row.Multimodal);
        Assert.NotNull(row.MultimodalCheckedUtc);
        Assert.Equal("replied", await fixture.Database.WeixinInboxMessages.Select(item => item.Status).SingleAsync());
    }

    /// <summary>整条只有语音时回不支持提示，不调用探针和模型，消息仍认领去重。</summary>
    /// <returns>语音消息验证任务。</returns>
    [Fact]
    public async Task VoiceOnlyMessageRepliesUnsupportedHint()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.Messages = [VoiceMessage(14)];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        Assert.Equal(0, fixture.Handler.ProbeCalls);
        Assert.Equal(0, fixture.Handler.ModelCalls);
        Assert.Equal(1, fixture.Handler.SendCalls);
        Assert.Contains("暂不支持语音/视频消息", fixture.Handler.SentTexts.Single());
        Assert.Equal("replied", await fixture.Database.WeixinInboxMessages.Select(item => item.Status).SingleAsync());
    }

    /// <summary>文件类型不受支持时，暂存校验的原因直接回复微信，消息按已回复收尾而不是未确认。</summary>
    /// <returns>不支持文件类型的回复验证任务。</returns>
    [Fact]
    public async Task UnsupportedFileTypeReasonIsReplied()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.CdnBytes = EncryptFixture(Encoding.ASCII.GetBytes("MZ fake executable bytes"), AesKeyBytes);
        fixture.Handler.Messages = [FileMessage(15, "工具.exe", AesKeyEncoded)];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        Assert.Equal(1, fixture.Handler.CdnCalls);
        Assert.Equal(0, fixture.Handler.ModelCalls);
        Assert.Equal(1, fixture.Handler.SendCalls);
        Assert.Contains("仅支持", fixture.Handler.SentTexts.Single());
        Assert.Equal("replied", await fixture.Database.WeixinInboxMessages.Select(item => item.Status).SingleAsync());
    }

    /// <summary>CDN 下载失败时回复明确原因和状态码，不静默丢弃也不误报 AI 失败。</summary>
    /// <returns>下载失败回复验证任务。</returns>
    [Fact]
    public async Task CdnFailureRepliesHint()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = await fixture.BindAsync();
        fixture.Handler.CdnStatus = HttpStatusCode.NotFound;
        fixture.Handler.Messages = [ImageMessage(16, AesKeyEncoded)];
        await fixture.Messages.PollOnceAsync("alice", account.Generation, CancellationToken.None);
        Assert.Equal(1, fixture.Handler.CdnCalls);
        Assert.Equal(0, fixture.Handler.ModelCalls);
        Assert.Equal(1, fixture.Handler.SendCalls);
        var sent = fixture.Handler.SentTexts.Single();
        Assert.Contains("附件没取下来", sent);
        Assert.Contains("404", sent);
        Assert.Equal("replied", await fixture.Database.WeixinInboxMessages.Select(item => item.Status).SingleAsync());
    }

    /// <summary>按协议加密测试媒体明文，生成 CDN 替身返回的密文。</summary>
    /// <param name="plain">待加密的原始字节。</param>
    /// <param name="key">十六字节密钥。</param>
    /// <returns>AES-128-ECB 加 PKCS7 填充后的密文。</returns>
    private static byte[] EncryptFixture(byte[] plain, byte[] key)
    {
        using var aes = Aes.Create();
        aes.Key = key;
        aes.Mode = CipherMode.ECB;
        aes.Padding = PaddingMode.PKCS7;
        using var encryptor = aes.CreateEncryptor();
        return encryptor.TransformFinalBlock(plain, 0, plain.Length);
    }

    /// <summary>解析一段 JSON 为独立元素，供媒体项解析单测使用。</summary>
    /// <param name="json">单个消息项的 JSON 文本。</param>
    /// <returns>脱离文档生命周期的元素副本。</returns>
    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    /// <summary>构造只有一张图片的入站消息，媒体字段按协议嵌套在 image_item.media。</summary>
    /// <param name="id">远程消息编号。</param>
    /// <param name="aesKey">协议编码后的密钥。</param>
    /// <returns>可供协议替身序列化的消息。</returns>
    private static object ImageMessage(long id, string aesKey)
    {
        return new
        {
            message_id = id, from_user_id = "scanner@im.wechat", to_user_id = "test-bot", message_type = 1,
            message_state = 2, context_token = "private-context-token",
            item_list = new[]
            {
                new { type = 2, image_item = new { media = new { encrypt_query_param = "encrypted-param-1", aes_key = aesKey, encrypt_type = 1 } } }
            }
        };
    }

    /// <summary>构造文字与图片同条到达的入站消息。</summary>
    /// <param name="id">远程消息编号。</param>
    /// <param name="text">用户文字。</param>
    /// <param name="aesKey">协议编码后的密钥。</param>
    /// <returns>可供协议替身序列化的消息。</returns>
    private static object TextImageMessage(long id, string text, string aesKey)
    {
        return new
        {
            message_id = id, from_user_id = "scanner@im.wechat", to_user_id = "test-bot", message_type = 1,
            message_state = 2, context_token = "private-context-token",
            item_list = new object[]
            {
                new { type = 1, text_item = new { text } },
                new { type = 2, image_item = new { media = new { encrypt_query_param = "encrypted-param-1", aes_key = aesKey, encrypt_type = 1 } } }
            }
        };
    }

    /// <summary>构造带文件名的文件入站消息，媒体字段嵌套在 file_item.media。</summary>
    /// <param name="id">远程消息编号。</param>
    /// <param name="fileName">微信声明的原始文件名。</param>
    /// <param name="aesKey">协议编码后的密钥。</param>
    /// <returns>可供协议替身序列化的消息。</returns>
    private static object FileMessage(long id, string fileName, string aesKey)
    {
        return new
        {
            message_id = id, from_user_id = "scanner@im.wechat", to_user_id = "test-bot", message_type = 1,
            message_state = 2, context_token = "private-context-token",
            item_list = new[]
            {
                new { type = 4, file_item = new { file_name = fileName, len = "24", media = new { encrypt_query_param = "encrypted-param-2", aes_key = aesKey, encrypt_type = 1 } } }
            }
        };
    }

    /// <summary>构造只有语音的入站消息，本期应回复不支持提示。</summary>
    /// <param name="id">远程消息编号。</param>
    /// <returns>可供协议替身序列化的消息。</returns>
    private static object VoiceMessage(long id)
    {
        return new
        {
            message_id = id, from_user_id = "scanner@im.wechat", to_user_id = "test-bot", message_type = 1,
            message_state = 2, context_token = "private-context-token",
            item_list = new[]
            {
                new { type = 3, voice_item = new { media = new { encrypt_query_param = "encrypted-param-3", aes_key = "unused", encrypt_type = 1 } } }
            }
        };
    }

    /// <summary>提供 SQLite、真实服务注册、附件暂存目录和 HTTP 协议替身的测试资源。</summary>
    private sealed class Fixture : IAsyncDisposable
    {
        /// <summary>维持内存数据库的连接。</summary>
        private SqliteConnection connection = null!;

        /// <summary>负责整个测试资源生命周期的服务容器。</summary>
        private ServiceProvider provider = null!;

        /// <summary>本测试专属的附件暂存根目录，释放时清理。</summary>
        private string attachmentRoot = "";

        /// <summary>当前测试的独立作用域。</summary>
        public AsyncServiceScope Scope { get; private set; }

        /// <summary>当前作用域的数据库。</summary>
        public OpenOrdersDbContext Database => Scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();

        /// <summary>实际扫码与绑定服务。</summary>
        public WeixinAccountService Accounts => Scope.ServiceProvider.GetRequiredService<WeixinAccountService>();

        /// <summary>实际长轮询和消息处理服务。</summary>
        public WeixinMessageService Messages => Scope.ServiceProvider.GetRequiredService<WeixinMessageService>();

        /// <summary>只用于测试的短期数据保护器。</summary>
        public IDataProtectionProvider Protection { get; } = new EphemeralDataProtectionProvider();

        /// <summary>微信、CDN 及模型服务的本地替身。</summary>
        public MediaHandler Handler { get; } = new();

        /// <summary>测试用户 alice 的已启用模型编号。</summary>
        public int ProviderId { get; private set; }

        /// <summary>构造真实 SQLite 模型、附件服务和应用服务，不启动真实微信后台接收。</summary>
        /// <returns>可释放的完整测试资源。</returns>
        public static async Task<Fixture> CreateAsync()
        {
            var fixture = new Fixture
            {
                connection = new SqliteConnection("Data Source=:memory:"),
                attachmentRoot = Path.Combine(Path.GetTempPath(), "OpenOrders-weixin-media-" + Guid.NewGuid().ToString("N"))
            };
            await fixture.connection.OpenAsync();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
            services.AddSingleton(fixture.Protection);
            services.AddDbContext<OpenOrdersDbContext>(options => options.UseSqlite(fixture.connection));
            services.AddScoped<McpClientService>();
            services.AddScoped(serviceProvider => new AiChatAttachmentService(
                fixture.attachmentRoot,
                serviceProvider.GetRequiredService<ILogger<AiChatAttachmentService>>()));
            services.AddOpenOrdersBotSharp(Path.Combine(Path.GetTempPath(), "OpenOrders-weixin-media-tests"));
            services.AddOpenOrdersWeixin();
            services.AddHttpClient("AiChat").ConfigurePrimaryHttpMessageHandler(() => fixture.Handler);
            services.AddHttpClient("Weixin").ConfigurePrimaryHttpMessageHandler(() => fixture.Handler);
            fixture.provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
            fixture.Scope = fixture.provider.CreateAsyncScope();
            await fixture.Database.Database.EnsureCreatedAsync();
            var model = new AiConfiguration
            {
                UserName = "alice",
                Kind = "provider",
                Name = "测试模型",
                Url = "https://model.example/v1",
                Model = "test-chat",
                ProviderModels = [new AiProviderModel { Name = "test-chat" }, new AiProviderModel { Name = "alternate-chat" }]
            };
            fixture.Database.AiConfigurations.Add(model);
            await fixture.Database.SaveChangesAsync();
            fixture.ProviderId = model.Id;
            return fixture;
        }

        /// <summary>使用本地替身完成一次真实服务绑定流程。</summary>
        /// <returns>可用于消息处理的加密绑定记录。</returns>
        public async Task<WeixinAccount> BindAsync()
        {
            var qr = await Accounts.BeginLoginAsync("alice", new(ProviderId, null, true, null), CancellationToken.None);
            await Accounts.PollLoginAsync("alice", new(qr.SessionId, null), CancellationToken.None);
            return await Database.WeixinAccounts.SingleAsync();
        }

        /// <summary>按依赖顺序释放服务作用域、容器、数据库连接和附件目录。</summary>
        /// <returns>资源释放任务。</returns>
        public async ValueTask DisposeAsync()
        {
            await Scope.DisposeAsync();
            await provider.DisposeAsync();
            await connection.DisposeAsync();
            if (Directory.Exists(attachmentRoot))
            {
                Directory.Delete(attachmentRoot, true);
            }
        }
    }

    /// <summary>模拟微信扫码与消息轮询、CDN 密文下载及模型回复，不产生外部网络请求。</summary>
    private sealed class MediaHandler : HttpMessageHandler
    {
        /// <summary>下一批次收到的远程消息。</summary>
        public List<object> Messages { get; set; } = [];

        /// <summary>CDN 下载应返回的密文字节。</summary>
        public byte[]? CdnBytes { get; set; }

        /// <summary>CDN 下载应返回的 HTTP 状态码，默认成功。</summary>
        public HttpStatusCode CdnStatus { get; set; } = HttpStatusCode.OK;

        /// <summary>探针应判定为不支持多模态，返回带图片关键词的四百错误。</summary>
        public bool ProbeUnsupported { get; set; }

        /// <summary>实际 CDN 下载次数。</summary>
        public int CdnCalls { get; private set; }

        /// <summary>实际探针调用次数，按探针固定文本识别。</summary>
        public int ProbeCalls { get; private set; }

        /// <summary>实际探针纯文本确认调用次数，按连通性测试固定文本识别。</summary>
        public int ProbeConfirmationCalls { get; private set; }

        /// <summary>实际对话模型调用次数，不含探针。</summary>
        public int ModelCalls { get; private set; }

        /// <summary>实际回复发送次数。</summary>
        public int SendCalls { get; private set; }

        /// <summary>最近一次对话模型请求正文，用于断言图片与文字已进入上下文。</summary>
        public string LastModelBody { get; private set; } = "";

        /// <summary>全部已发送回复的文字内容。</summary>
        public List<string> SentTexts { get; } = [];

        /// <summary>依据固定路径返回协议兼容的合成响应，CDN 路径返回原始密文字节。</summary>
        /// <param name="request">应用实际发出的 HTTP 请求。</param>
        /// <param name="cancellationToken">请求取消标记。</param>
        /// <returns>本地协议响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.PathAndQuery;
            var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            if (path.Contains("c2c/download", StringComparison.Ordinal))
            {
                CdnCalls++;
                return new HttpResponseMessage(CdnStatus) { Content = new ByteArrayContent(CdnBytes ?? []) };
            }

            object response;
            if (path.Contains("get_bot_qrcode", StringComparison.Ordinal))
            {
                response = new { qrcode = "private-remote-qrcode", qrcode_img_content = "https://example.invalid/weixin-media-qr" };
            }
            else if (path.Contains("get_qrcode_status", StringComparison.Ordinal))
            {
                response = new
                {
                    status = "confirmed", redirect_host = "ilinkai2.weixin.qq.com", bot_token = "private-weixin-token",
                    ilink_bot_id = "test-bot", ilink_user_id = "scanner@im.wechat", baseurl = WeixinProtocolClient.DefaultBaseUrl
                };
            }
            else if (path.EndsWith("getupdates", StringComparison.Ordinal))
            {
                response = new { ret = 0, msgs = Messages, get_updates_buf = "cursor-next" };
            }
            else if (path.EndsWith("sendmessage", StringComparison.Ordinal))
            {
                SendCalls++;
                using var sent = JsonDocument.Parse(body);
                SentTexts.Add(sent.RootElement.GetProperty("msg").GetProperty("item_list")[0]
                    .GetProperty("text_item").GetProperty("text").GetString() ?? "");
                response = new { ret = 0, errmsg = "" };
            }
            else if (body.Contains("Reply with the single word OK.", StringComparison.Ordinal))
            {
                ProbeCalls++;
                if (ProbeUnsupported)
                {
                    return new HttpResponseMessage(HttpStatusCode.BadRequest)
                    {
                        Content = new StringContent(
                            """{"error":{"message":"image input is not supported for this model"}}""",
                            Encoding.UTF8,
                            "application/json")
                    };
                }

                response = Completion();
            }
            else if (body.Contains("连接测试，请只回复 OK。", StringComparison.Ordinal))
            {
                ProbeConfirmationCalls++;
                response = Completion();
            }
            else
            {
                ModelCalls++;
                LastModelBody = body;
                response = Completion();
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(response), Encoding.UTF8, "application/json")
            };
        }

        /// <summary>构造与 OpenAI 兼容的固定对话完成响应。</summary>
        /// <returns>包含一句中文回复的完成对象。</returns>
        private static object Completion()
        {
            return new
            {
                id = "weixin-media-test", @object = "chat.completion", created = 1, model = "test-chat",
                choices = new[] { new { index = 0, message = new { role = "assistant", content = "中文回复：已收到。" }, finish_reason = "stop" } },
                usage = new { prompt_tokens = 1, completion_tokens = 1, total_tokens = 2 }
            };
        }
    }
}
