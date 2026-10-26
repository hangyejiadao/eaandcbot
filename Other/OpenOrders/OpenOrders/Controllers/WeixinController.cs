using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Application.Services;

namespace OpenOrders.Controllers;

/// <summary>提供当前用户微信扫码、模型设置和解除绑定 API，不返回机器人凭证。</summary>
/// <param name="database">按用户筛选的网站配置和微信绑定数据库。</param>
/// <param name="accounts">扫码及账号管理服务。</param>
/// <param name="logger">记录微信接口异常链和完整堆栈的日志。</param>
[ApiController]
[Authorize]
[Route("api/weixin")]
public sealed class WeixinController(
    OpenOrdersDbContext database,
    WeixinAccountService accounts,
    ILogger<WeixinController>? logger = null,
    WeixinOutboundQueue? outboundQueue = null) : ControllerBase
{
    /// <summary>上下文凭据的预计有效时长（小时）；微信不下发准确的过期时间，此值按经验估算，仅供页面显示预计剩余时间参考。</summary>
    private const int ContextValidHours = 24;

    /// <summary>获取由认证信息确定的当前用户名。</summary>
    private string Owner => User.Identity!.Name!;

    /// <summary>读取本人模型、绑定摘要、最近处理状态及未过期二维码。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>不含微信凭证或消息正文的状态 JSON。</returns>
    [HttpGet("state")]
    public async Task<IActionResult> GetState(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var configurations = await database.AiConfigurations
            .AsNoTracking()
            .Include(item => item.ProviderModels)
            .Where(item => item.UserName == Owner
                && item.Enabled
                && (item.Kind == "provider" || item.Kind == "skill"))
            .ToListAsync(cancellationToken);
        var configurationViews = configurations.Select(item => new
        {
            item.Id,
            item.Kind,
            item.Name,
            item.Model,
            models = item.ProviderModels.Count > 0
                ? item.ProviderModels.Select(model => model.Name).OrderBy(name => name).ToArray()
                : string.IsNullOrWhiteSpace(item.Model) ? [] : new[] { item.Model }
        }).ToList();
        var account = await database.WeixinAccounts
            .AsNoTracking()
            .Where(item => item.UserName == Owner)
            .Select(item => new
            {
                item.BotId,
                item.ProviderId,
                item.Model,
                item.SkillId,
                item.Enabled,
                item.Status,
                item.LastError,
                item.LastPollUtc
            })
            .SingleOrDefaultAsync(cancellationToken);
        var recent = await database.WeixinInboxMessages
            .AsNoTracking()
            .Where(item => item.UserName == Owner)
            .OrderByDescending(item => item.CreatedUtc)
            .Take(10)
            .Select(item => new { item.Id, item.Status, item.Error, item.CreatedUtc })
            .ToListAsync(cancellationToken);
        bool hasContext = await database.WeixinConversations
            .AsNoTracking()
            .AnyAsync(item => item.UserName == Owner && item.ProtectedContextToken != "", cancellationToken);
        DateTime? contextUpdatedUtc = await database.WeixinConversations
            .AsNoTracking()
            .Where(item => item.UserName == Owner && item.ProtectedContextToken != "")
            .MaxAsync(item => item.ContextUpdatedUtc, cancellationToken);
        return Ok(new
        {
            configurations = configurationViews,
            account,
            recent,
            hasContext,
            contextUpdatedUtc,
            contextExpiresUtc = contextUpdatedUtc?.AddHours(ContextValidHours),
            login = accounts.GetPendingLogin(Owner)
        });
    }

    /// <summary>创建本人独享二维码，并校验拟使用的模型与 Skill。</summary>
    /// <param name="input">当前用户选定的 AI 配置。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>本地二维码图片及扫码状态。</returns>
    [HttpPost("begin")]
    public Task<IActionResult> Begin(
        [FromBody] WeixinSettingsInput input,
        CancellationToken cancellationToken)
    {
        return ExecuteAsync(() => accounts.BeginLoginAsync(Owner, input, cancellationToken));
    }

    /// <summary>查询本人扫码结果或提交手机配对码。</summary>
    /// <param name="input">本人本地会话编号和可选配对码。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>安全的扫码状态视图。</returns>
    [HttpPost("poll")]
    public Task<IActionResult> Poll(
        [FromBody] WeixinLoginInput input,
        CancellationToken cancellationToken)
    {
        return ExecuteAsync(() => accounts.PollLoginAsync(Owner, input, cancellationToken));
    }

    /// <summary>保存本人现有绑定的模型、Skill 和接收开关。</summary>
    /// <param name="input">接收开关及 AI 配置。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保存确认或安全错误说明。</returns>
    [HttpPost("save")]
    public Task<IActionResult> Save(
        [FromBody] WeixinSettingsInput input,
        CancellationToken cancellationToken)
    {
        return ExecuteAsync(async () =>
        {
            await accounts.SaveAsync(Owner, input, cancellationToken);
            return new { success = true };
        });
    }

    /// <summary>删除本人本地凭证及待扫码状态并取消接收。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>解除本地绑定确认。</returns>
    [HttpPost("disconnect")]
    public Task<IActionResult> Disconnect(CancellationToken cancellationToken)
    {
        return ExecuteAsync(async () =>
        {
            await accounts.DisconnectAsync(Owner, cancellationToken);
            return new { success = true };
        });
    }

    /// <summary>直接向当前用户已授权的微信私聊投递文字，不调用模型。</summary>
    /// <param name="input">文字内容和可选的幂等调用标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>微信接口确认接收后的分段数量。</returns>
    [HttpPost("messages")]
    public Task<IActionResult> SendMessage(
        [FromBody] WeixinDirectMessageInput input,
        CancellationToken cancellationToken)
    {
        return ExecuteAsync(async () =>
        {
            WeixinOutboundQueue queue = outboundQueue
                ?? HttpContext.RequestServices.GetRequiredService<WeixinOutboundQueue>();
            int parts = await queue.SendAsync(Owner, input.Text, input.ClientId, cancellationToken);
            return new { success = true, parts };
        });
    }

    /// <typeparam name="T">可以安全序列化的操作结果类型。</typeparam>
    /// <param name="operation">已绑定当前用户的业务操作。</param>
    /// <returns>操作结果或经过脱敏的错误 JSON。</returns>
    private async Task<IActionResult> ExecuteAsync<T>(Func<Task<T>> operation)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            return Ok(await operation());
        }
        catch (ArgumentException exception)
        {
            logger?.LogError(exception, "微信账号操作参数异常，TraceId={TraceId}", HttpContext.TraceIdentifier);
            HttpContext.Features.Set(new HandledRequestError(exception.GetType().FullName!, exception.Message));
            return StatusCode(
                StatusCodes.Status400BadRequest,
                new { error = exception.Message, traceId = HttpContext.TraceIdentifier });
        }
        catch (Exception exception) when (exception is WeixinProtocolException
            or HttpRequestException
            or IOException
            or System.Text.Json.JsonException
            or InvalidOperationException
            or DbUpdateException
            or OperationCanceledException)
        {
            logger?.LogError(exception, "微信账号操作失败，TraceId={TraceId}", HttpContext.TraceIdentifier);
            string message = exception switch
            {
                WeixinProtocolException protocol => $"微信接口返回错误码 {protocol.Code}，请稍后重试；登录失效时需重新扫码。",
                System.Security.Cryptography.CryptographicException => "微信登录或私聊凭证无法解密，请重新扫码绑定。",
                InvalidOperationException invalidOperation => invalidOperation.Message,
                HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError } => "无法解析微信接口域名，请检查服务器 DNS。",
                HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError } => "微信接口 TLS 连接失败，请检查服务器证书和系统时间。",
                HttpRequestException => "服务器无法连接微信接口，请检查出站 HTTPS 网络。",
                OperationCanceledException => "微信接口请求超时或已取消，请稍后重试。",
                System.Text.Json.JsonException => "微信接口返回了无法解析的响应，请稍后重试或检查服务器网络代理。",
                DbUpdateException => "微信绑定保存失败，请检查服务器数据库是否可写。",
                _ => "微信连接暂未成功，请检查模型设置并重新生成二维码。"
            };
            int status = exception is OperationCanceledException
                ? StatusCodes.Status504GatewayTimeout
                : exception is DbUpdateException
                    ? StatusCodes.Status500InternalServerError
                    : StatusCodes.Status502BadGateway;
            HttpContext.Features.Set(new HandledRequestError(exception.GetType().FullName!, message));
            return StatusCode(status, new { error = message, traceId = HttpContext.TraceIdentifier });
        }
    }
}
