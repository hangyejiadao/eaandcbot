using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证对话附件的内容识别、归属校验、文本提取与多模态模型请求。</summary>
public sealed class AiChatAttachmentTests
{
    /// <summary>验证图片按内容识别暂存，认领后文件落入消息目录。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task StagesAndClaimsImageByContent()
    {
        string root = CreateRoot();
        var service = new AiChatAttachmentService(root, NullLogger<AiChatAttachmentService>.Instance);
        byte[] png = TestImageFactory.CreatePng();
        var staged = await service.StageAsync("alice", "截图.png", new MemoryStream(png), CancellationToken.None);
        Assert.Equal("image/png", staged.ContentType);
        Assert.True(staged.IsImage);
        var claimed = await service.ClaimAsync("alice", [staged.Id], 42, CancellationToken.None);
        var item = Assert.Single(claimed);
        Assert.StartsWith("files/42/", item.StoragePath);
        Assert.Null(item.ExtractedText);
        Assert.True(File.Exists(Path.Combine(root, item.StoragePath)));
        string data = await service.BuildImageDataAsync(item.StoragePath, CancellationToken.None) ?? "";
        Assert.StartsWith("data:image/png;base64,", data);
    }

    /// <summary>验证伪装扩展名的可执行内容和超限文件会被拒绝。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task RejectsExecutableContentAndOversizeFiles()
    {
        string root = CreateRoot();
        var service = new AiChatAttachmentService(root, NullLogger<AiChatAttachmentService>.Instance);
        byte[] executable = Encoding.ASCII.GetBytes("MZ fake executable content");
        var typeError = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.StageAsync("alice", "说明.png", new MemoryStream(executable), CancellationToken.None));
        Assert.Contains("仅支持", typeError.Message);
        byte[] oversized = new byte[AiChatAttachmentService.MaximumFileBytes + 1];
        await Assert.ThrowsAsync<AiAttachmentSizeException>(() =>
            service.StageAsync("alice", "大图.png", new MemoryStream(oversized), CancellationToken.None));
    }

    /// <summary>验证附件不能被其他用户认领，单条消息附件数量受限。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task RejectsForeignOwnerAndTooManyAttachments()
    {
        string root = CreateRoot();
        var service = new AiChatAttachmentService(root, NullLogger<AiChatAttachmentService>.Instance);
        var staged = await service.StageAsync(
            "alice", "图.png", new MemoryStream(TestImageFactory.CreatePng()), CancellationToken.None);
        var ownerError = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ClaimAsync("bob", [staged.Id], 1, CancellationToken.None));
        Assert.Contains("失效", ownerError.Message);
        var ids = new List<string>();
        for (int index = 0; index < AiChatAttachmentService.MaximumAttachmentsPerMessage + 1; index++)
        {
            var extra = await service.StageAsync(
                "alice", $"图{index}.png", new MemoryStream(TestImageFactory.CreatePng()), CancellationToken.None);
            ids.Add(extra.Id);
        }

        var countError = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ClaimAsync("alice", ids, 1, CancellationToken.None));
        Assert.Contains("最多", countError.Message);
    }

    /// <summary>验证文本附件提取正文，PDF 只登记元数据不提取正文。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task ExtractsTextAndRegistersPdfMetadata()
    {
        string root = CreateRoot();
        var service = new AiChatAttachmentService(root, NullLogger<AiChatAttachmentService>.Instance);
        var text = await service.StageAsync(
            "alice", "笔记.md", new MemoryStream(Encoding.UTF8.GetBytes("你好，附件正文")), CancellationToken.None);
        var claimedText = Assert.Single(await service.ClaimAsync("alice", [text.Id], 7, CancellationToken.None));
        Assert.Equal("你好，附件正文", claimedText.ExtractedText);
        byte[] pdf = Encoding.ASCII.GetBytes("%PDF-1.4 fake body");
        var document = await service.StageAsync("alice", "报告.pdf", new MemoryStream(pdf), CancellationToken.None);
        Assert.Equal("application/pdf", document.ContentType);
        var claimedPdf = Assert.Single(await service.ClaimAsync("alice", [document.Id], 7, CancellationToken.None));
        Assert.Null(claimedPdf.ExtractedText);
    }

    /// <summary>验证多模态模型收到图片内容块，非多模态模型在调用模型前被拒绝。</summary>
    /// <param name="multimodal">所选模型是否开启多模态。</param>
    /// <returns>异步测试任务。</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChatSendsImageOnlyForMultimodalModel(bool multimodal)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        string root = CreateRoot();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddDbContext<OpenOrdersDbContext>(options => options.UseSqlite(connection));
        var handler = new ReplyHandler();
        services.AddHttpClient("AiChat").ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddHttpClient();
        services.AddScoped<McpClientService>();
        services.AddScoped(_ => new AiChatAttachmentService(root, NullLogger<AiChatAttachmentService>.Instance));
        services.AddOpenOrdersBotSharp(Path.Combine(Path.GetTempPath(), "OpenOrders-BotSharp-attachment-tests"));
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
        await db.Database.EnsureCreatedAsync();
        var protector = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("OpenOrders.AiSecrets.v1");
        var configuration = new AiConfiguration
        {
            UserName = "alice",
            Kind = "provider",
            Name = "测试模型",
            Url = "https://model.example/v1",
            Model = "test-chat",
            Secret = protector.Protect("test-api-key"),
            ProviderModels = [new AiProviderModel { Name = "test-chat", Multimodal = multimodal }]
        };
        db.Add(configuration);
        await db.SaveChangesAsync();
        var attachments = scope.ServiceProvider.GetRequiredService<AiChatAttachmentService>();
        var staged = await attachments.StageAsync(
            "alice", "截图.png", new MemoryStream(TestImageFactory.CreatePng()), CancellationToken.None);
        var chat = scope.ServiceProvider.GetRequiredService<BotSharpChatService>();
        var result = await chat.ChatAsync(
            "alice",
            0,
            configuration.Id,
            null,
            "看看这张图",
            CancellationToken.None,
            modelName: "test-chat",
            attachmentIds: [staged.Id]);
        if (multimodal)
        {
            Assert.Equal(200, result.StatusCode);
            Assert.Equal(1, handler.RequestCount);
            Assert.Contains("\"image_url\"", handler.LastBody);
            Assert.Contains("data:image/png;base64,", handler.LastBody);
            var row = await db.AiMessageAttachments.SingleAsync();
            Assert.Equal("image/png", row.ContentType);
            Assert.True(File.Exists(Path.Combine(root, row.StoragePath)));
        }
        else
        {
            Assert.Equal(400, result.StatusCode);
            Assert.Contains("多模态", result.Error);
            Assert.Equal(0, handler.RequestCount);
            Assert.False(await db.AiMessageAttachments.AnyAsync());
        }
    }

    /// <summary>创建隔离的附件根目录。</summary>
    /// <returns>临时目录完整路径。</returns>
    private static string CreateRoot()
    {
        return Path.Combine(Path.GetTempPath(), "OpenOrders-AttachmentTests", Guid.NewGuid().ToString("N"));
    }

    /// <summary>记录模型请求并返回固定回复的模拟处理器。</summary>
    private sealed class ReplyHandler : HttpMessageHandler
    {
        /// <summary>最后一次模型请求的序列化内容。</summary>
        public string LastBody { get; private set; } = "";

        /// <summary>模型请求次数。</summary>
        public int RequestCount { get; private set; }

        /// <summary>返回固定的聊天完成响应。</summary>
        /// <param name="request">模型客户端生成的请求。</param>
        /// <param name="cancellationToken">测试取消标记。</param>
        /// <returns>模拟模型响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            RequestCount++;
            string body = JsonSerializer.Serialize(new
            {
                id = "attachment-reply",
                @object = "chat.completion",
                created = 1700000000,
                model = "test-chat",
                choices = new[]
                {
                    new { index = 0, finish_reason = "stop", message = new { role = "assistant", content = "已看到附件" } }
                },
                usage = new { prompt_tokens = 5, completion_tokens = 5, total_tokens = 10 }
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }
    }
}
