using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.Services;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Controllers;

/// <summary>接收 EA 的消息通知并转发到站内已绑定微信：EA 无法使用网站登录态，改用与 EA WebSocket 通道相同的共享令牌鉴权，消息经微信直发队列投递给所有已绑定微信的网站用户。</summary>
/// <param name="database">读取微信绑定账号的数据库。</param>
/// <param name="eaSettings">解析当前生效的 EA 共享令牌。</param>
/// <param name="outboundQueue">微信直发队列，负责分段与失败重试。</param>
/// <param name="logger">记录推送失败的完整异常链。</param>
[ApiController]
[AllowAnonymous]
[Route("api/weixin/ea-messages")]
public sealed class EaWeixinPushController(
    OpenOrdersDbContext database,
    EaCommunicationSettingsService eaSettings,
    WeixinOutboundQueue outboundQueue,
    ILogger<EaWeixinPushController> logger) : ControllerBase
{
    /// <summary>请求正文允许的最大字节数，EA 通知远小于此上限，超出直接拒绝以防滥用。</summary>
    private const int MaxBodyBytes = 64 * 1024;

    /// <summary>接收一条 EA 通知并推送到微信。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>投递成功返回接收人数；令牌无效返回 401，未配置令牌返回 503，无微信绑定返回 409，全部投递失败返回 502。</returns>
    [HttpPost]
    public async Task<IActionResult> Push(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        string expectedToken = await eaSettings.GetWsTokenAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(expectedToken))
        {
            logger.LogError("EA 微信推送被拒绝：网站尚未配置 EA 共享令牌");
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new { error = "网站尚未配置 EA 共享令牌，无法校验推送来源。" });
        }

        string? providedToken = Request.Headers["X-Ea-Token"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(providedToken))
        {
            providedToken = Request.Query["token"].FirstOrDefault();
        }

        if (!IsTokenValid(providedToken, expectedToken))
        {
            logger.LogError("EA 微信推送被拒绝：令牌无效");
            return Unauthorized(new { error = "EA 共享令牌无效。" });
        }

        string body = await ReadBodyAsync(cancellationToken);
        string? text = ExtractText(body);
        if (string.IsNullOrWhiteSpace(text))
        {
            return BadRequest(new { error = "推送内容为空。" });
        }

        List<string> recipients = await database.WeixinAccounts
            .AsNoTracking()
            .Where(item => item.Status != "expired")
            .Select(item => item.UserName)
            .Distinct()
            .OrderBy(name => name)
            .ToListAsync(cancellationToken);
        if (recipients.Count == 0)
        {
            return StatusCode(
                StatusCodes.Status409Conflict,
                new { error = "尚无网站用户绑定微信，无法投递。" });
        }

        using var sendTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        sendTimeout.CancelAfter(TimeSpan.FromSeconds(30));
        int delivered = 0;
        foreach (string recipient in recipients)
        {
            try
            {
                await outboundQueue.SendAsync(recipient, text, null, sendTimeout.Token);
                delivered++;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "EA 微信推送投递失败，用户={UserName}，内容长度={TextLength}",
                    recipient,
                    text.Length);
            }
        }

        if (delivered == 0)
        {
            return StatusCode(
                StatusCodes.Status502BadGateway,
                new { error = "微信投递全部失败，请检查微信绑定与私聊上下文是否可用。" });
        }

        return Ok(new { success = true, delivered });
    }

    /// <summary>以定长比较校验调用方令牌，避免计时侧信道。</summary>
    /// <param name="providedToken">调用方经请求头或查询参数提供的令牌。</param>
    /// <param name="expectedToken">网站当前生效的 EA 共享令牌。</param>
    /// <returns>两者完全一致时返回 true。</returns>
    private static bool IsTokenValid(string? providedToken, string expectedToken)
    {
        if (string.IsNullOrWhiteSpace(providedToken))
        {
            return false;
        }

        byte[] providedBytes = Encoding.UTF8.GetBytes(providedToken.Trim());
        byte[] expectedBytes = Encoding.UTF8.GetBytes(expectedToken);
        return CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }

    /// <summary>读取请求正文并限制最大长度。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>正文文本；超出上限时只返回上限内的部分并由后续解析决定是否可用。</returns>
    private async Task<string> ReadBodyAsync(CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var builder = new StringBuilder();
        char[] buffer = new char[4096];
        int read;
        while ((read = await reader.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
        {
            builder.Append(buffer, 0, read);
            if (builder.Length > MaxBodyBytes)
            {
                break;
            }
        }

        return builder.ToString();
    }

    /// <summary>从请求正文中提取要推送的文字：兼容企业微信机器人格式的 text.content、本站直发格式的 Text/text、通用 content 字段，以及纯文本正文。</summary>
    /// <param name="body">原始请求正文。</param>
    /// <returns>提取到的文字；正文为空时返回空。</returns>
    private static string? ExtractText(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        string trimmed = body.Trim();
        if (!trimmed.StartsWith('{'))
        {
            return trimmed;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(trimmed);
            JsonElement root = document.RootElement;
            string? fromTextObject = GetNestedContent(root, "text");
            if (!string.IsNullOrWhiteSpace(fromTextObject))
            {
                return fromTextObject;
            }

            string? fromContent = GetStringProperty(root, "content");
            if (!string.IsNullOrWhiteSpace(fromContent))
            {
                return fromContent;
            }

            string? fromText = GetStringProperty(root, "text");
            if (!string.IsNullOrWhiteSpace(fromText))
            {
                return fromText;
            }

            string? fromMessage = GetStringProperty(root, "message");
            if (!string.IsNullOrWhiteSpace(fromMessage))
            {
                return fromMessage;
            }

            return null;
        }
        catch (JsonException)
        {
            return trimmed;
        }
    }

    /// <summary>读取对象型属性下的 content 字符串（如企业微信格式的 text.content）。</summary>
    /// <param name="root">JSON 根元素。</param>
    /// <param name="propertyName">对象型属性名，大小写不敏感。</param>
    /// <returns>content 字符串；结构不符时返回空。</returns>
    private static string? GetNestedContent(JsonElement root, string propertyName)
    {
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.Object)
            {
                return GetStringProperty(property.Value, "content");
            }
        }

        return null;
    }

    /// <summary>读取指定名称的字符串属性，大小写不敏感。</summary>
    /// <param name="element">JSON 对象元素。</param>
    /// <param name="propertyName">属性名。</param>
    /// <returns>字符串值；不存在或不是字符串时返回空。</returns>
    private static string? GetStringProperty(JsonElement element, string propertyName)
    {
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.String)
            {
                return property.Value.GetString();
            }
        }

        return null;
    }
}
