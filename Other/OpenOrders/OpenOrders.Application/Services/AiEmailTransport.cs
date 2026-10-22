using System.Text;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace OpenOrders.Application.Services;

/// <summary>保存不含密码的 SMTP 参数；收件人只能通过配置页修改。</summary>
/// <param name="Host">SMTP 主机名，不包含协议、端口或路径。</param>
/// <param name="Port">SMTP 端口，范围为 1 至 65535。</param>
/// <param name="Security">ssl 使用隐式 TLS；starttls 要求连接升级为 TLS。</param>
/// <param name="UserName">SMTP 登录账号。</param>
/// <param name="FromAddress">发件邮箱地址。</param>
/// <param name="FromName">UTF-8 发件人显示名称。</param>
/// <param name="ToAddress">配置页授权的唯一收件邮箱。</param>
public sealed record AiEmailSettings(
    string Host,
    int Port,
    string Security,
    string UserName,
    string FromAddress,
    string FromName,
    string ToAddress);

/// <summary>提供可替换的 SMTP 投递边界，测试时无需连接真实邮箱。</summary>
public interface IAiEmailTransport
{
    /// <summary>通过强制 TLS 和账号认证提交 UTF-8 纯文本邮件，不自动重试。</summary>
    /// <param name="settings">已验证的本人 SMTP 配置。</param>
    /// <param name="password">仅用于本次认证的解密授权码。</param>
    /// <param name="subject">已验证且不含换行的主题。</param>
    /// <param name="body">邮件纯文本正文。</param>
    /// <param name="messageId">稳定的邮件消息标识。</param>
    /// <param name="cancellationToken">发送取消及超时标记。</param>
    /// <returns>SMTP 服务器接受邮件后完成的任务。</returns>
    Task SendAsync(AiEmailSettings settings, string password, string subject, string body,
        string messageId, CancellationToken cancellationToken);
}

/// <summary>使用 MailKit 发送邮件，保留系统证书校验并要求 TLS。</summary>
/// <param name="logger">记录 SMTP 连接关闭异常链和完整堆栈的日志。</param>
public sealed class AiEmailTransport(ILogger<AiEmailTransport> logger) : IAiEmailTransport
{
    /// <inheritdoc/>
    public async Task SendAsync(AiEmailSettings settings, string password, string subject, string body,
        string messageId, CancellationToken cancellationToken)
    {
        using var message = CreateMessage(settings, subject, body, messageId);
        using var client = new SmtpClient();
        client.Timeout = 30000;
        var security = settings.Security == "ssl" ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await client.ConnectAsync(settings.Host, settings.Port, security, cancellationToken);
        await client.AuthenticateAsync(settings.UserName, password, cancellationToken);
        await client.SendAsync(message, cancellationToken);
        // 邮件已经被服务器接受，退出连接失败不能把成功提交改报为失败。
        try
        {
            await client.DisconnectAsync(true, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or MailKit.ProtocolException or OperationCanceledException)
        {
            logger.LogError(exception, "SMTP 已接收邮件，但连接关闭失败");
            // Dispose 负责释放连接；不重新提交邮件。
        }
    }

    /// <summary>构建明确采用 UTF-8 的纯文本 MIME 邮件，供 SMTP 投递及编码验证使用。</summary>
    /// <param name="settings">已经验证的发件、收件配置。</param>
    /// <param name="subject">邮件主题。</param>
    /// <param name="body">含中文和换行的正文。</param>
    /// <param name="messageId">稳定的邮件标识。</param>
    /// <returns>可序列化发送的 MIME 邮件。</returns>
    public static MimeMessage CreateMessage(AiEmailSettings settings, string subject, string body, string messageId)
    {
        var message = new MimeMessage
        {
            Subject = subject,
            MessageId = messageId
        };
        message.From.Add(new MailboxAddress(Encoding.UTF8, settings.FromName, settings.FromAddress));
        message.To.Add(MailboxAddress.Parse(settings.ToAddress));
        var text = new TextPart("plain");
        text.SetText(Encoding.UTF8, body);
        message.Body = text;
        return message;
    }
}
