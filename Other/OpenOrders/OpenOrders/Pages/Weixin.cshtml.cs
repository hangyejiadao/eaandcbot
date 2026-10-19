using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Data;
using OpenOrders.Services;

namespace OpenOrders.Pages;

/// <summary>提供当前网站用户的微信扫码、模型设置和解除绑定入口，不返回任何机器人凭证。</summary>
/// <param name="database">按用户筛选的网站配置和微信绑定数据库。</param>
/// <param name="accounts">扫码及账号管理服务。</param>
[Authorize]
public sealed class WeixinModel(OpenOrdersDbContext database, WeixinAccountService accounts) : PageModel
{
    /// <summary>由网站认证确定的当前用户，不能由请求正文覆盖。</summary>
    private string Owner => User.Identity!.Name!;

    /// <summary>读取本人模型、绑定摘要、最近处理状态及未过期二维码。</summary>
    /// <returns>不含微信凭证或消息正文的状态 JSON。</returns>
    public async Task<IActionResult> OnGetStateAsync()
    {
        Response.Headers.CacheControl = "no-store";
        var configurations = await database.AiConfigurations.AsNoTracking().Where(item => item.UserName == Owner
            && item.Enabled && (item.Kind == "provider" || item.Kind == "skill"))
            .Select(item => new { item.Id, item.Kind, item.Name, item.Model }).ToListAsync(HttpContext.RequestAborted);
        var account = await database.WeixinAccounts.AsNoTracking().Where(item => item.UserName == Owner)
            .Select(item => new { item.BotId, item.ProviderId, item.SkillId, item.Enabled, item.Status, item.LastError, item.LastPollUtc })
            .SingleOrDefaultAsync(HttpContext.RequestAborted);
        var recent = await database.WeixinInboxMessages.AsNoTracking().Where(item => item.UserName == Owner)
            .OrderByDescending(item => item.CreatedUtc).Take(10)
            .Select(item => new { item.Id, item.Status, item.Error, item.CreatedUtc }).ToListAsync(HttpContext.RequestAborted);
        return new JsonResult(new { configurations, account, recent, login = accounts.GetPendingLogin(Owner) });
    }

    /// <summary>创建本人独享二维码，并校验拟使用的模型与 Skill。</summary>
    /// <param name="input">网站用户选定的 AI 配置。</param>
    /// <returns>本地二维码图片及扫码状态。</returns>
    public async Task<IActionResult> OnPostBeginAsync([FromBody] WeixinSettingsInput input)
    {
        return await ExecuteAsync(async () => await accounts.BeginLoginAsync(Owner, input, HttpContext.RequestAborted));
    }

    /// <summary>查询本人扫码结果或提交手机配对码，登录凭证只保存在服务端。</summary>
    /// <param name="input">本人本地会话编号和可选配对码。</param>
    /// <returns>安全的扫码状态视图。</returns>
    public async Task<IActionResult> OnPostPollAsync([FromBody] WeixinLoginInput input)
    {
        return await ExecuteAsync(async () => await accounts.PollLoginAsync(Owner, input, HttpContext.RequestAborted));
    }

    /// <summary>保存本人现有绑定的模型、Skill 和接收开关。</summary>
    /// <param name="input">接收开关及 AI 配置。</param>
    /// <returns>保存确认或安全错误说明。</returns>
    public async Task<IActionResult> OnPostSaveAsync([FromBody] WeixinSettingsInput input)
    {
        return await ExecuteAsync(async () =>
        {
            await accounts.SaveAsync(Owner, input, HttpContext.RequestAborted);
            return new { success = true };
        });
    }

    /// <summary>删除本人本地凭证及待扫码状态并取消接收，不删除已有 AI 历史。</summary>
    /// <returns>解除本地绑定确认。</returns>
    public async Task<IActionResult> OnPostDisconnectAsync()
    {
        return await ExecuteAsync(async () =>
        {
            await accounts.DisconnectAsync(Owner, HttpContext.RequestAborted);
            return new { success = true };
        });
    }

    /// <summary>统一处理账号操作，避免微信接口正文、配对码或 token 出现在响应及请求日志中。</summary>
    /// <typeparam name="T">可以安全序列化的界面结果类型。</typeparam>
    /// <param name="operation">已绑定当前网站用户的业务操作。</param>
    /// <returns>操作结果或经过脱敏的错误 JSON。</returns>
    private async Task<IActionResult> ExecuteAsync<T>(Func<Task<T>> operation)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            return new JsonResult(await operation());
        }
        catch (ArgumentException exception)
        {
            return new JsonResult(new { error = exception.Message }) { StatusCode = 400 };
        }
        catch (Exception exception) when (exception is WeixinProtocolException or HttpRequestException
            or IOException or System.Text.Json.JsonException or InvalidOperationException or DbUpdateException or OperationCanceledException)
        {
            return new JsonResult(new { error = "微信连接暂未成功，请检查网络或稍后重新扫码。" }) { StatusCode = 502 };
        }
    }
}
