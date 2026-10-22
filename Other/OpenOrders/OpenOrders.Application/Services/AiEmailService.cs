using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BotSharp.Abstraction.Functions.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>配置页提交的邮件参数；密码单独加密，不放入配置正文。</summary>
/// <param name="Id">配置编号；零表示新增。</param>
/// <param name="Name">用户可识别的配置名称。</param>
/// <param name="Settings">不含密码的 SMTP 参数。</param>
/// <param name="Password">新授权码；留空保留已保存值。</param>
/// <param name="ClearPassword">是否清除旧授权码。</param>
/// <param name="Enabled">是否允许聊天及定时任务使用。</param>
public sealed record AiEmailSaveInput(int Id, string Name, AiEmailSettings Settings,
    string? Password, bool ClearPassword, bool Enabled);

/// <summary>向界面和 AI 返回 SMTP 提交结果，成功不代表收件箱最终送达。</summary>
/// <param name="Success">SMTP 是否已接受邮件。</param>
/// <param name="DeliveryId">可用于查询及去重的回执编号。</param>
/// <param name="ToAddress">配置页授权的收件地址。</param>
/// <param name="Message">不包含敏感配置的结果说明。</param>
public sealed record AiEmailResult(bool Success, Guid DeliveryId, string ToAddress, string Message);

/// <summary>按当前用户隔离邮件配置，提供不泄露授权码的读取与去重发送工具。</summary>
/// <param name="database">当前作用域的配置、会话及投递回执数据库。</param>
/// <param name="protection">用于加密 SMTP 授权码的数据保护服务。</param>
/// <param name="transport">实际 SMTP 投递实现。</param>
/// <param name="logger">只记录回执编号和异常类型的诊断日志。</param>
public sealed class AiEmailService(OpenOrdersDbContext database, IDataProtectionProvider protection,
    IAiEmailTransport transport, ILogger<AiEmailService> logger)
{
    /// <summary>使用与已有 AI 密钥一致的保护用途，授权码仅在发送时解密。</summary>
    private IDataProtector Protector => protection.CreateProtector("OpenOrders.AiSecrets.v1");

    /// <summary>验证并保存本人 SMTP 配置，启用时要求已保存授权码。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="input">配置页输入；不接受模型调用。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>已保存的配置编号。</returns>
    /// <exception cref="ArgumentException">参数无效、配置不属于本人或启用时缺少授权码。</exception>
    public async Task<int> SaveAsync(string owner, AiEmailSaveInput input, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 100
            || (input.Password?.Length ?? 0) > 4000)
        {
            throw new ArgumentException("请填写配置名称（最多 100 字），授权码最多 4000 字符。");
        }
        var settings = Validate(input.Settings);
        var configuration = input.Id == 0
            ? new AiConfiguration { UserName = owner, Kind = "email" }
            : await database.AiConfigurations.SingleOrDefaultAsync(
                item => item.Id == input.Id && item.UserName == owner && item.Kind == "email", cancellationToken);
        if (configuration == null)
        {
            throw new ArgumentException("邮件配置不存在或无权访问。");
        }
        var secret = input.ClearPassword ? "" : configuration.Secret;
        if (!string.IsNullOrWhiteSpace(input.Password))
        {
            secret = Protector.Protect(input.Password.Trim());
        }
        if (input.Enabled && string.IsNullOrEmpty(secret))
        {
            throw new ArgumentException("请先填写 SMTP 授权码，再启用邮件配置。");
        }
        configuration.Name = input.Name.Trim();
        configuration.Type = "smtp";
        configuration.Url = "";
        configuration.Model = "";
        configuration.Content = JsonSerializer.Serialize(settings);
        configuration.Secret = secret;
        configuration.Enabled = input.Enabled;
        if (input.Id == 0)
        {
            database.AiConfigurations.Add(configuration);
        }
        await database.SaveChangesAsync(cancellationToken);
        return configuration.Id;
    }

    /// <summary>验证 SMTP 主机、强制加密方式及单一邮箱地址，拒绝头部注入。</summary>
    /// <param name="settings">待验证的非敏感参数。</param>
    /// <returns>去除首尾空白并规范化邮箱后的参数。</returns>
    /// <exception cref="ArgumentException">必填项、长度、主机名、邮箱或加密方式无效。</exception>
    public static AiEmailSettings Validate(AiEmailSettings settings)
    {
        if (settings == null || string.IsNullOrWhiteSpace(settings.Host) || settings.Host.Length > 253
            || Uri.CheckHostName(settings.Host.Trim()) == UriHostNameType.Unknown
            || settings.Port is < 1 or > 65535 || settings.Security is not ("ssl" or "starttls")
            || string.IsNullOrWhiteSpace(settings.UserName) || settings.UserName.Length > 320
            || (settings.FromName?.Length ?? 0) > 100)
        {
            throw new ArgumentException("请检查 SMTP 主机、端口、登录账号和加密方式（SSL/TLS 或 STARTTLS）。");
        }
        if (settings.UserName.Any(char.IsControl) || (settings.FromName?.Any(char.IsControl) ?? false))
        {
            throw new ArgumentException("账号及发件人名称不能包含换行或控制字符。");
        }
        return settings with
        {
            Host = settings.Host.Trim(),
            UserName = settings.UserName.Trim(),
            FromAddress = NormalizeAddress(settings.FromAddress),
            ToAddress = NormalizeAddress(settings.ToAddress),
            FromName = settings.FromName?.Trim() ?? ""
        };
    }

    /// <summary>将纯邮箱地址规范化，不允许显示名称、多个收件人或换行。</summary>
    /// <param name="value">配置页提供的单一邮箱。</param>
    /// <returns>经过 MimeKit 解析的邮箱地址。</returns>
    private static string NormalizeAddress(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 320 || value.Any(char.IsControl)
            || !MailboxAddress.TryParse(value.Trim(), out var address)
            || !string.Equals(value.Trim(), address.Address, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("发件和收件地址必须是单一有效邮箱，不能包含显示名称或换行。");
        }
        return address.Address;
    }

    /// <summary>为每轮模型请求建立独享的配置读取和邮件发送工具定义。</summary>
    /// <returns>不允许模型指定 SMTP 密码、服务器或收件人的工具。</returns>
    public static IReadOnlyList<FunctionDef> GetToolDefinitions()
    {
        return
        [
            BuildTool("list_email_configurations", "读取当前用户已启用的邮件配置编号、名称、发件及固定收件邮箱，不返回授权码。发邮件前先读取可用配置。",
                """{"type":"object","properties":{},"additionalProperties":false}"""),
            BuildTool("send_email", "使用当前用户已保存且启用的 SMTP 配置向固定收件人发送纯文本邮件，支持中文。"
                + "仅在用户要求发邮件或定时任务要求邮件投递时调用；不要索取或传入密码。"
                + "只有 success=true 才能确认 SMTP 已接受邮件；失败或未确认时如实说明，不自动重复发送。", """
                {
                  "type":"object",
                  "properties":{
                    "configurationId":{"type":"integer","description":"list_email_configurations 返回的本人邮件配置编号"},
                    "subject":{"type":"string","description":"邮件主题，最多200字符，不含换行"},
                    "body":{"type":"string","description":"完整的纯文本正文，最多64000字符，支持中文和换行"}
                  },
                  "required":["configurationId","subject","body"],
                  "additionalProperties":false
                }
                """)
        ];
    }

    /// <summary>从固定 JSON 协议创建 BotSharp 工具；调用方释放参数文档。</summary>
    /// <param name="name">服务端固定工具名称。</param>
    /// <param name="description">用途和副作用说明。</param>
    /// <param name="schema">应用提供的固定参数协议。</param>
    /// <returns>本轮独享的函数定义。</returns>
    private static FunctionDef BuildTool(string name, string description, string schema)
    {
        var parameters = JsonSerializer.Deserialize<FunctionParametersDef>(schema) ?? new FunctionParametersDef();
        parameters.Properties ??= JsonDocument.Parse("{}");
        return new FunctionDef { Name = name, Description = description, Parameters = parameters };
    }

    /// <summary>执行当前用户的邮件工具；配置、归属和收件人均由服务端确定。</summary>
    /// <param name="owner">已经认证的用户。</param>
    /// <param name="conversationId">已持久化的本人会话。</param>
    /// <param name="requestKey">本轮已持久化的用户消息编号，用于发送去重。</param>
    /// <param name="name">已注册的邮件工具名称。</param>
    /// <param name="arguments">模型提交的参数 JSON。</param>
    /// <param name="cancellationToken">请求及总超时取消标记。</param>
    /// <returns>不含授权码的 JSON 配置摘要或投递回执。</returns>
    public async Task<string> ExecuteToolAsync(string owner, int conversationId, string requestKey,
        string name, string arguments, CancellationToken cancellationToken)
    {
        try
        {
            using var input = JsonDocument.Parse(arguments);
            if (input.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("工具参数必须是 JSON 对象。");
            }
            if (name == "list_email_configurations")
            {
                var configurations = await database.AiConfigurations.AsNoTracking()
                    .Where(item => item.UserName == owner && item.Kind == "email" && item.Enabled)
                    .OrderBy(item => item.Id).ToListAsync(cancellationToken);
                var summaries = configurations.Select(item =>
                {
                    var settings = JsonSerializer.Deserialize<AiEmailSettings>(item.Content);
                    return new { item.Id, item.Name, settings?.FromAddress, settings?.ToAddress, hasPassword = item.Secret != "" };
                });
                return JsonSerializer.Serialize(new { success = true, configurations = summaries });
            }
            if (name != "send_email" || !input.RootElement.TryGetProperty("configurationId", out var id)
                || !id.TryGetInt32(out var configurationId)
                || !input.RootElement.TryGetProperty("subject", out var subject)
                || subject.ValueKind != JsonValueKind.String
                || !input.RootElement.TryGetProperty("body", out var body) || body.ValueKind != JsonValueKind.String)
            {
                throw new ArgumentException("发送邮件需要 configurationId、subject 和 body。");
            }
            var result = await SendAsync(owner, configurationId, subject.GetString()!, body.GetString()!,
                requestKey, conversationId, cancellationToken);
            return JsonSerializer.Serialize(new { success = result.Success, result.DeliveryId, result.ToAddress, result.Message });
        }
        catch (Exception exception) when (exception is ArgumentException or JsonException or InvalidOperationException)
        {
            logger.LogError(exception, "邮件工具调用失败，用户={UserName}，函数={FunctionName}", owner, name);
            return JsonSerializer.Serialize(new { success = false, error = "邮件工具参数或配置无效，请检查配置编号、主题和正文；不能使用其他用户的配置。" });
        }
    }

    /// <summary>认领一次邮件提交并保存结果；同轮相同邮件不重复发送，异常结果不自动重试。</summary>
    /// <param name="owner">已认证用户。</param>
    /// <param name="configurationId">本人启用的邮件配置编号。</param>
    /// <param name="subject">不含控制字符且最多 200 字的主题。</param>
    /// <param name="body">最多 64000 字的纯文本正文。</param>
    /// <param name="requestKey">由服务端生成的来源标识。</param>
    /// <param name="conversationId">本人会话编号；测试邮件传入零，不写入聊天历史。</param>
    /// <param name="cancellationToken">请求取消标记，另限制 SMTP 总耗时 30 秒。</param>
    /// <returns>邮件提交回执或已持久化的同轮回执。</returns>
    /// <exception cref="ArgumentException">配置不可用、归属不符或主题正文无效。</exception>
    public async Task<AiEmailResult> SendAsync(string owner, int configurationId, string subject, string body,
        string requestKey, int conversationId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(requestKey)
            || string.IsNullOrWhiteSpace(subject) || subject.Length > 200 || subject.Any(char.IsControl)
            || string.IsNullOrWhiteSpace(body) || body.Length > 64000)
        {
            throw new ArgumentException("请填写主题（最多 200 字，不含换行）和正文（最多 64000 字）。");
        }
        if (conversationId != 0 && !await database.AiConversations.AnyAsync(
            item => item.Id == conversationId && item.UserName == owner, cancellationToken))
        {
            throw new ArgumentException("对话不存在或无权访问。");
        }
        var configuration = await database.AiConfigurations.AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == configurationId && item.UserName == owner && item.Kind == "email" && item.Enabled,
            cancellationToken);
        if (configuration == null || string.IsNullOrEmpty(configuration.Secret))
        {
            throw new ArgumentException("请先保存并启用含 SMTP 授权码的本人邮件配置。");
        }
        var settings = Validate(JsonSerializer.Deserialize<AiEmailSettings>(configuration.Content)
            ?? throw new ArgumentException("邮件配置内容无效，请重新保存。"));
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(
            new { requestKey, configurationId, settings.ToAddress, subject, body }))));
        var existing = await database.AiEmailDeliveries.AsNoTracking().SingleOrDefaultAsync(
            item => item.UserName == owner && item.DeduplicationKey == key, cancellationToken);
        if (existing != null)
        {
            return ToResult(existing);
        }
        var delivery = new AiEmailDelivery
        {
            UserName = owner,
            DeduplicationKey = key,
            ConfigurationId = configurationId,
            ToAddress = settings.ToAddress
        };
        database.AiEmailDeliveries.Add(delivery);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            database.Entry(delivery).State = EntityState.Detached;
            existing = await database.AiEmailDeliveries.AsNoTracking().SingleOrDefaultAsync(
                item => item.UserName == owner && item.DeduplicationKey == key, cancellationToken);
            if (existing == null)
            {
                throw;
            }
            return ToResult(existing);
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            var password = Protector.Unprotect(configuration.Secret);
            await transport.SendAsync(settings, password, subject, body,
                $"{delivery.Id:N}@openorders.local", timeout.Token);
            delivery.Status = "sent";
            delivery.Message = "SMTP 服务器已接受邮件，请检查收件箱或垃圾邮件。";
        }
        catch (Exception exception) when (exception is IOException or System.Net.Sockets.SocketException
            or MailKit.ProtocolException or MailKit.CommandException or MailKit.Security.AuthenticationException
            or MailKit.Security.SslHandshakeException or CryptographicException or OperationCanceledException)
        {
            logger.LogError(exception, "邮件提交未确认，回执={DeliveryId}", delivery.Id);
            delivery.Status = "unconfirmed";
            delivery.Message = exception is CryptographicException
                ? "SMTP 授权码无法解密，请在邮件配置中重新输入并保存。"
                : "邮件提交未获确认，请检查 SMTP 配置和收件箱；本次不会自动重试。";
        }
        if (conversationId != 0)
        {
            database.AiMessages.Add(new AiMessage
            {
                AiConversationId = conversationId,
                Role = delivery.Status == "sent" ? "assistant" : "error",
                Content = $"邮件回执 {delivery.Id}：{delivery.Message} 收件人：{delivery.ToAddress}"
            });
        }
        using var saveTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await database.SaveChangesAsync(saveTimeout.Token);
        return ToResult(delivery);
    }

    /// <summary>从持久化记录生成不含敏感配置的投递回执。</summary>
    /// <param name="delivery">首次操作或重复请求对应的记录。</param>
    /// <returns>SMTP 接受状态、收件邮箱及回执编号。</returns>
    private static AiEmailResult ToResult(AiEmailDelivery delivery)
    {
        var message = delivery.Status == "sending"
            ? "邮件提交尚未确认（可能仍在处理或上次进程已中断），本次不会重复发送，请检查收件箱。"
            : delivery.Message;
        return new(delivery.Status == "sent", delivery.Id, delivery.ToAddress, message);
    }
}
