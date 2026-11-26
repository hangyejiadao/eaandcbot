using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;

namespace OpenOrders.Pages;

/// <summary>
/// MT5 账号页：维护账号档案（登录号、服务器与到达终端的 MCP 配置），一键把同一个终端切换到目标账号——
/// 切换时临时输入该账号密码（不保存），网站经 MCP 的 login 工具换号、确认生效后让 EA 重新加载配置；
/// 页面展示终端实时账号与当前档案的对账状态，对账不一致时下单会被拦截。
/// </summary>
/// <param name="accounts">MT5 账号档案服务。</param>
/// <param name="logger">当前页面日志。</param>
[Authorize]
public sealed class Mt5AccountsModel(
    Mt5AccountService accounts,
    ILogger<Mt5AccountsModel> logger) : PageModel
{
    /// <summary>档案列表中的一行：档案本体、绑定的 MCP 配置名，以及终端当前是否正登录着这个账号。</summary>
    /// <param name="Profile">账号档案。</param>
    /// <param name="McpName">绑定的 MCP 配置显示名称；配置已不存在时为占位说明。</param>
    /// <param name="IsTerminalCurrent">终端实时登录号与该档案登录号相同（且服务器对得上）时为 true。</param>
    public sealed record ProfileRow(
        Mt5AccountProfile Profile,
        string McpName,
        bool IsTerminalCurrent);

    /// <summary>页面顶部错误提示；无错误时为空。</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>页面顶部成功提示；无提示时为空。</summary>
    public string? SuccessMessage { get; private set; }

    /// <summary>当前档案的对账状态；页面加载后必有值。</summary>
    public Mt5AccountStatus? Status { get; private set; }

    /// <summary>经 MCP 实时查到的终端当前账号；没有可用配置或查询失败时为空，失败原因在 TerminalAccountError。</summary>
    public TradeAccountDto? TerminalAccount { get; private set; }

    /// <summary>终端实时账号查询失败的说明；成功时为空。</summary>
    public string? TerminalAccountError { get; private set; }

    /// <summary>全部账号档案的展示行。</summary>
    public IReadOnlyList<ProfileRow> Rows { get; private set; } = [];

    /// <summary>全部 MCP 配置，供编辑表单的下拉选择（含已停用的）。</summary>
    public IReadOnlyList<AiConfiguration> McpConfigurations { get; private set; } = [];

    /// <summary>正在编辑的档案编号；为空表示新建档案。</summary>
    [BindProperty]
    public int? EditId { get; set; }

    /// <summary>表单中的档案名称。</summary>
    [BindProperty]
    public string ProfileName { get; set; } = string.Empty;

    /// <summary>表单中选中的 MCP 配置编号。</summary>
    [BindProperty]
    public int McpConfigurationId { get; set; }

    /// <summary>表单中的 MT5 登录号。</summary>
    [BindProperty]
    public string Login { get; set; } = string.Empty;

    /// <summary>表单中的 MT5 服务器名。</summary>
    [BindProperty]
    public string Server { get; set; } = string.Empty;

    /// <summary>打开页面：加载对账状态、终端实时账号与档案列表；带 edit 参数时把对应档案回填到编辑表单。</summary>
    /// <param name="edit">要编辑的档案编号；为空时表单保持新建状态。</param>
    /// <param name="cancellationToken">本次加载取消标记。</param>
    /// <returns>页面结果。</returns>
    public async Task<IActionResult> OnGetAsync(int? edit, CancellationToken cancellationToken)
    {
        await LoadStateAsync(cancellationToken);
        if (edit != null)
        {
            ProfileRow? row = Rows.FirstOrDefault(item => item.Profile.Id == edit.Value);
            if (row != null)
            {
                EditId = row.Profile.Id;
                ProfileName = row.Profile.Name;
                McpConfigurationId = row.Profile.McpConfigurationId;
                Login = row.Profile.Login;
                Server = row.Profile.Server;
            }
        }

        return Page();
    }

    /// <summary>保存档案（新建或更新）：校验与落库由账号服务完成，失败原因直接展示。</summary>
    /// <param name="cancellationToken">本次保存取消标记。</param>
    /// <returns>页面结果，含保存结果提示。</returns>
    public async Task<IActionResult> OnPostSaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            Mt5AccountProfile profile = await accounts.SaveProfileAsync(
                EditId,
                ProfileName,
                McpConfigurationId,
                Login,
                Server,
                User.Identity?.Name ?? string.Empty,
                cancellationToken);
            SuccessMessage = $"账号档案「{profile.Name}」已保存。切换时输入该账号的 MT5 密码即可让终端换号。";
            EditId = profile.Id;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            logger.LogError(exception, "保存 MT5 账号档案失败。");
            ErrorMessage = exception.Message;
        }

        await LoadStateAsync(cancellationToken);
        return Page();
    }

    /// <summary>把终端切换到目标档案的账号：密码由行内表单临时提交、只用于这次登录调用；切换与确认、EA 加载都由账号服务完成，对账未通过时以错误样式提示（切换标记已生效、下单保持拦截）。</summary>
    /// <param name="profileId">要切换到的档案编号。</param>
    /// <param name="password">目标账号的 MT5 密码，页面临时输入，不保存。</param>
    /// <param name="cancellationToken">本次切换取消标记。</param>
    /// <returns>页面结果，含切换与对账提示。</returns>
    public async Task<IActionResult> OnPostSwitchAsync(
        int profileId,
        string password,
        CancellationToken cancellationToken)
    {
        try
        {
            Mt5AccountStatus status = await accounts.SwitchAsync(
                profileId,
                password,
                User.Identity?.Name ?? string.Empty,
                cancellationToken);
            string name = status.Profile?.Name ?? string.Empty;
            if (status.Consistent)
            {
                SuccessMessage = $"已切换到「{name}」。{status.Message}";
            }
            else
            {
                ErrorMessage = $"已切换到「{name}」，但对账未通过：{status.Message}处理好之前，EA 下单与自动交易会被拦截（行情与因子不受影响）。";
            }
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            logger.LogError(exception, "切换 MT5 终端账号失败，档案编号={ProfileId}。", profileId);
            ErrorMessage = exception.Message;
        }

        await LoadStateAsync(cancellationToken);
        return Page();
    }

    /// <summary>删除一个非当前档案。</summary>
    /// <param name="profileId">要删除的档案编号。</param>
    /// <param name="cancellationToken">本次删除取消标记。</param>
    /// <returns>页面结果，含删除结果提示。</returns>
    public async Task<IActionResult> OnPostDeleteAsync(int profileId, CancellationToken cancellationToken)
    {
        try
        {
            await accounts.DeleteProfileAsync(
                profileId,
                User.Identity?.Name ?? string.Empty,
                cancellationToken);
            SuccessMessage = "账号档案已删除。";
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            logger.LogError(exception, "删除 MT5 账号档案失败，档案编号={ProfileId}。", profileId);
            ErrorMessage = exception.Message;
        }

        await LoadStateAsync(cancellationToken);
        return Page();
    }

    /// <summary>加载页面状态：对账结论、终端实时账号（优先用当前档案的配置查询，没有当前档案时用任一档案的启用配置）与档案列表。</summary>
    /// <param name="cancellationToken">本次加载取消标记。</param>
    /// <returns>异步任务。</returns>
    private async Task LoadStateAsync(CancellationToken cancellationToken)
    {
        Status = await accounts.GetStatusAsync(cancellationToken);
        McpConfigurations = await accounts.ListMcpConfigurationsAsync(cancellationToken);
        IReadOnlyList<Mt5AccountProfile> profiles = await accounts.ListProfilesAsync(cancellationToken);
        TerminalAccount = Status.McpAccount;
        if (TerminalAccount == null)
        {
            AiConfiguration? probe = profiles
                .Select(profile => McpConfigurations.FirstOrDefault(
                    item => item.Id == profile.McpConfigurationId && item.Enabled))
                .FirstOrDefault(configuration => configuration != null);
            if (probe != null)
            {
                (TradeAccountDto? queried, string? error) = await accounts.QueryAccountAsync(
                    probe,
                    cancellationToken);
                TerminalAccount = queried;
                TerminalAccountError = error;
            }
        }

        var rows = new List<ProfileRow>();
        foreach (Mt5AccountProfile profile in profiles)
        {
            AiConfiguration? configuration = McpConfigurations.FirstOrDefault(
                item => item.Id == profile.McpConfigurationId);
            bool isTerminalCurrent = TerminalAccount != null
                && string.Equals(profile.Login, TerminalAccount.Login.Trim(), StringComparison.Ordinal)
                && (TerminalAccount.Server.Length == 0
                    || string.Equals(profile.Server, TerminalAccount.Server.Trim(), StringComparison.OrdinalIgnoreCase));
            rows.Add(new ProfileRow(
                profile,
                configuration?.Name ?? "（配置已删除）",
                isTerminalCurrent));
        }

        Rows = rows;
    }
}
