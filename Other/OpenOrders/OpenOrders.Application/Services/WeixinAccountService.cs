using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using QRCoder;

namespace OpenOrders.Application.Services;

/// <summary>网站提交的微信模型和接收开关，不接受浏览器提供的 bot_token。</summary>
/// <param name="ProviderId">本人启用的模型配置。</param>
/// <param name="SkillId">本人启用的可选 Skill。</param>
/// <param name="Enabled">绑定确认或保存设置后是否启用接收。</param>
/// <param name="Model">项目内选择的模型；空值使用项目默认模型。</param>
public sealed record WeixinSettingsInput(int ProviderId, int? SkillId, bool Enabled = true, string? Model = null);

/// <summary>提交本地扫码状态查询或手机微信显示的配对码。</summary>
/// <param name="SessionId">属于当前网站用户的本地会话编号。</param>
/// <param name="VerifyCode">可选的手机配对数字，不记录到日志。</param>
public sealed record WeixinLoginInput(Guid SessionId, string? VerifyCode);

/// <summary>可返回浏览器的扫码视图，不含微信机器人凭证。</summary>
/// <param name="SessionId">本地会话编号。</param>
/// <param name="Status">扫码状态。</param>
/// <param name="Image">本地生成的 PNG 数据地址。</param>
/// <param name="ExpiresUtc">二维码本地过期时间。</param>
/// <param name="Message">适合界面展示的中文状态说明。</param>
public sealed record WeixinLoginView(Guid SessionId, string Status, string? Image, DateTime ExpiresUtc, string Message);

/// <summary>管理个人微信扫码绑定、凭证加密、模型选择及解除绑定。</summary>
/// <param name="database">当前用户的配置及绑定数据库。</param>
/// <param name="protocol">微信公开 iLink 协议客户端。</param>
/// <param name="runtime">按用户隔离的短期扫码及后台任务协调器。</param>
/// <param name="protection">加密微信登录凭证的数据保护服务。</param>
public sealed class WeixinAccountService(OpenOrdersDbContext database, WeixinProtocolClient protocol,
    WeixinRuntime runtime, IDataProtectionProvider protection)
{
    /// <summary>验证模型和 Skill 归属，扫码和修改设置均不能使用他人配置。</summary>
    /// <param name="owner">网站认证用户。</param>
    /// <param name="input">用户选择的模型和 Skill。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>验证后的项目内模型名称。</returns>
    /// <exception cref="ArgumentException">模型或 Skill 未启用、不存在或不属于当前用户。</exception>
    private async Task<string> ValidateSettingsAsync(string owner, WeixinSettingsInput input, CancellationToken cancellationToken)
    {
        AiConfiguration? provider = string.IsNullOrWhiteSpace(owner)
            ? null
            : await database.AiConfigurations
                .AsNoTracking()
                .Include(item => item.ProviderModels)
                .SingleOrDefaultAsync(
                    item => item.Id == input.ProviderId
                        && item.UserName == owner
                        && item.Kind == "provider"
                        && item.Enabled,
                    cancellationToken);
        if (provider == null)
        {
            throw new ArgumentException("所选大模型请求地址未启用、已停用或不属于当前用户，请刷新页面后重试。");
        }
        string selectedModel = string.IsNullOrWhiteSpace(input.Model)
            ? provider.Model.Trim()
            : input.Model.Trim();
        bool available = provider.ProviderModels.Count == 0
            ? string.Equals(provider.Model, selectedModel, StringComparison.OrdinalIgnoreCase)
            : provider.ProviderModels.Any(item =>
                string.Equals(item.Name, selectedModel, StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(selectedModel) || !available)
        {
            throw new ArgumentException("所选模型不存在或不属于当前启用的大模型项目。");
        }
        if (input.SkillId.HasValue && !await database.AiConfigurations.AnyAsync(
            item => item.Id == input.SkillId && item.UserName == owner && item.Kind == "skill" && item.Enabled,
            cancellationToken))
        {
            throw new ArgumentException("所选 Skill 不存在、未启用或不属于当前用户。");
        }
        return selectedModel;
    }

    /// <summary>获取官方二维码并在服务端生成图片，一个网站用户只保留一个短期扫码流程。</summary>
    /// <param name="owner">已认证网站用户。</param>
    /// <param name="input">绑定后需要使用的本人 AI 配置。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>不含 token 的本地扫码视图。</returns>
    public async Task<WeixinLoginView> BeginLoginAsync(string owner, WeixinSettingsInput input, CancellationToken cancellationToken)
    {
        string selectedModel = await ValidateSettingsAsync(owner, input, cancellationToken);
        var response = await protocol.CreateQrAsync(cancellationToken);
        var qrCode = WeixinProtocolClient.ReadString(response, "qrcode");
        var content = WeixinProtocolClient.ReadString(response, "qrcode_img_content");
        if (string.IsNullOrWhiteSpace(qrCode) || qrCode.Length > 4096 || string.IsNullOrWhiteSpace(content)
            || System.Text.Encoding.UTF8.GetByteCount(content) > 2000)
        {
            throw new InvalidOperationException("微信服务未返回有效二维码，请稍后重试。");
        }
        var png = PngByteQRCodeHelper.GetQRCode(content, QRCodeGenerator.ECCLevel.M, 6);
        var login = new WeixinPendingLogin(input.ProviderId, input.SkillId, qrCode,
            "data:image/png;base64," + Convert.ToBase64String(png), input.Enabled, selectedModel);
        var gate = runtime.GetGate(owner);
        await gate.WaitAsync(cancellationToken);
        try
        {
            foreach (var pending in runtime.Logins)
            {
                if (pending.Value.ExpiresUtc <= DateTime.UtcNow)
                {
                    runtime.Logins.TryRemove(pending);
                }
            }
            runtime.Logins[owner] = login;
            return ToView(login);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>读取并处理扫码结果，绑定凭证仅加密写入当前用户数据库记录。</summary>
    /// <param name="owner">已认证网站用户。</param>
    /// <param name="input">本地会话编号和可选手机配对码。</param>
    /// <param name="cancellationToken">浏览器请求取消标记。</param>
    /// <returns>等待、配对、过期、已绑定等状态。</returns>
    public async Task<WeixinLoginView> PollLoginAsync(string owner, WeixinLoginInput input, CancellationToken cancellationToken)
    {
        if (!runtime.Logins.TryGetValue(owner, out var login) || login.Id != input.SessionId
            || login.ExpiresUtc <= DateTime.UtcNow)
        {
            throw new ArgumentException("二维码已过期或不属于当前用户，请重新生成。");
        }
        if (!string.IsNullOrEmpty(input.VerifyCode) && (input.VerifyCode.Length > 16 || !input.VerifyCode.All(char.IsAsciiDigit)))
        {
            throw new ArgumentException("请输入手机微信显示的数字配对码，最多 16 位。");
        }
        if (!await login.PollGate.WaitAsync(0, cancellationToken))
        {
            return ToView(login);
        }
        try
        {
            JsonElement response;
            try
            {
                response = await protocol.PollQrAsync(login.BaseUrl, login.QrCode, input.VerifyCode, cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return ToView(login);
            }
            var gate = runtime.GetGate(owner);
            await gate.WaitAsync(cancellationToken);
            try
            {
                if (!runtime.Logins.TryGetValue(owner, out var current) || current.Id != login.Id)
                {
                    throw new ArgumentException("二维码已被替换或取消，请使用当前二维码。");
                }
                login.Status = WeixinProtocolClient.ReadString(response, "status");
                if (login.Status == "scaned_but_redirect")
                {
                    login.BaseUrl = WeixinProtocolClient.NormalizeBaseUrl(WeixinProtocolClient.ReadString(response, "redirect_host"));
                }
                if (login.Status == "confirmed")
                {
                    await BindAsync(owner, login, response, cancellationToken);
                }
                if (login.Status is "confirmed" or "expired" or "verify_code_blocked" or "binded_redirect")
                {
                    runtime.Logins.TryRemove(new KeyValuePair<string, WeixinPendingLogin>(owner, login));
                }
                return ToView(login);
            }
            finally
            {
                gate.Release();
            }
        }
        finally
        {
            login.PollGate.Release();
        }
    }

    /// <summary>校验确认结果并保存扫码人的独占账号，取消旧绑定接收任务。</summary>
    /// <param name="owner">网站认证用户。</param>
    /// <param name="login">已持有用户锁的本地扫码状态。</param>
    /// <param name="response">只在服务端解析的微信确认结果。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>绑定持久化任务。</returns>
    private async Task BindAsync(string owner, WeixinPendingLogin login, JsonElement response, CancellationToken cancellationToken)
    {
        string selectedModel = await ValidateSettingsAsync(owner,
            new(login.ProviderId, login.SkillId, login.Enabled, login.Model), cancellationToken);
        var token = WeixinProtocolClient.ReadString(response, "bot_token");
        var botId = WeixinProtocolClient.ReadString(response, "ilink_bot_id");
        var userId = WeixinProtocolClient.ReadString(response, "ilink_user_id");
        var baseUrl = WeixinProtocolClient.ReadString(response, "baseurl");
        if (string.IsNullOrWhiteSpace(token) || token.Length > 8192 || token.Any(char.IsControl)
            || string.IsNullOrWhiteSpace(botId) || botId.Length > 256 || string.IsNullOrWhiteSpace(userId) || userId.Length > 256)
        {
            throw new InvalidOperationException("微信确认结果缺少完整凭证或扫码人标识，尚未绑定，请重新扫码。");
        }
        if (await database.WeixinAccounts.AnyAsync(item => item.BotId == botId && item.UserName != owner, cancellationToken))
        {
            throw new ArgumentException("这个微信机器人已经绑定其他网站用户，请先解除原绑定。");
        }
        var account = await database.WeixinAccounts.SingleOrDefaultAsync(item => item.UserName == owner, cancellationToken);
        if (account == null)
        {
            account = new WeixinAccount { UserName = owner };
            database.WeixinAccounts.Add(account);
        }
        account.BaseUrl = WeixinProtocolClient.NormalizeBaseUrl(string.IsNullOrEmpty(baseUrl) ? login.BaseUrl : baseUrl);
        account.BotId = botId;
        account.AllowedUserId = userId;
        account.ProtectedToken = protection.CreateProtector("OpenOrders.WeixinTokens.v1").Protect(token);
        account.ProviderId = login.ProviderId;
        account.Model = selectedModel;
        account.SkillId = login.SkillId;
        account.Cursor = "";
        account.Generation = Guid.NewGuid();
        account.Enabled = login.Enabled;
        account.Status = login.Enabled ? "connected" : "paused";
        account.LastError = null;
        runtime.CancelReceiver(owner);
        await database.SaveChangesAsync(cancellationToken);
    }

    /// <summary>保存模型或暂停接收，取消旧任务及待扫码流程；恢复时继续使用持久化游标。</summary>
    /// <param name="owner">网站认证用户。</param>
    /// <param name="input">本人模型、Skill 和接收开关。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>设置保存任务。</returns>
    public async Task SaveAsync(string owner, WeixinSettingsInput input, CancellationToken cancellationToken)
    {
        string? selectedModel = null;
        if (input.Enabled)
        {
            selectedModel = await ValidateSettingsAsync(owner, input, cancellationToken);
        }
        var gate = runtime.GetGate(owner);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var account = await database.WeixinAccounts.SingleOrDefaultAsync(item => item.UserName == owner, cancellationToken)
                ?? throw new ArgumentException("请先扫码绑定个人微信。");
            if (input.Enabled && account.Status == "expired")
            {
                throw new ArgumentException("微信登录已经失效，请重新扫码绑定。");
            }
            if (input.Enabled)
            {
                account.ProviderId = input.ProviderId;
                account.Model = selectedModel ?? "";
                account.SkillId = input.SkillId;
            }
            account.Enabled = input.Enabled;
            account.Generation = Guid.NewGuid();
            account.Status = input.Enabled ? "connected" : account.Status == "expired" ? "expired" : "paused";
            account.LastError = null;
            runtime.CancelReceiver(owner);
            await database.SaveChangesAsync(cancellationToken);
            runtime.Logins.TryRemove(owner, out _);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>删除本地微信凭证并取消未完成扫码及接收，保留既有 AI 历史和去重记录。</summary>
    /// <param name="owner">网站认证用户。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>解除本地绑定任务。</returns>
    public async Task DisconnectAsync(string owner, CancellationToken cancellationToken)
    {
        var gate = runtime.GetGate(owner);
        await gate.WaitAsync(cancellationToken);
        try
        {
            runtime.Logins.TryRemove(owner, out _);
            runtime.CancelReceiver(owner);
            await database.WeixinAccounts.Where(item => item.UserName == owner).ExecuteDeleteAsync(cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>取得本人仍有效的扫码视图，页面刷新后可继续扫码。</summary>
    /// <param name="owner">网站认证用户。</param>
    /// <returns>尚未过期的扫码视图；不存在时为空。</returns>
    public WeixinLoginView? GetPendingLogin(string owner)
    {
        return runtime.Logins.TryGetValue(owner, out var login) && login.ExpiresUtc > DateTime.UtcNow ? ToView(login) : null;
    }

    /// <summary>把内存扫码状态转换为不含凭证的中文界面视图。</summary>
    /// <param name="login">属于当前用户的扫码状态。</param>
    /// <returns>可安全序列化的视图。</returns>
    private static WeixinLoginView ToView(WeixinPendingLogin login)
    {
        var message = login.Status switch
        {
            "confirmed" => login.Enabled ? "微信已连接。请从扫码的微信账号向机器人发送文字消息。"
                : "微信绑定已保存，当前已暂停接收；开启接收并保存设置后生效。",
            "scaned" or "scaned_but_redirect" => "已扫码，请在手机微信中继续确认连接。",
            "need_verifycode" => "请输入手机微信显示的数字配对码。",
            "expired" => "二维码已过期，请重新生成。",
            "verify_code_blocked" => "配对码多次错误，请稍后重新生成二维码。",
            "binded_redirect" => "微信提示已经绑定；请检查已有连接，当前流程没有取得新凭证。",
            _ => "请用手机微信扫描二维码，并在手机上确认连接。"
        };
        var image = login.Status is "confirmed" or "expired" or "verify_code_blocked" or "binded_redirect" ? null : login.Image;
        return new(login.Id, login.Status, image, login.ExpiresUtc, message);
    }
}
