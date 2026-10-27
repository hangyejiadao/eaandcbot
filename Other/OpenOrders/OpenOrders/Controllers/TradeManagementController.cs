using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.Services;

namespace OpenOrders.Controllers;

/// <summary>提供订单管理接口：经站点已保存的 MT5 MCP 配置查看账户、持仓与挂单，并执行平仓、删单和止盈止损修改。</summary>
/// <param name="trades">MT5 交易管理服务。</param>
/// <param name="logger">记录参数校验异常及完整堆栈的诊断日志。</param>
[ApiController]
[Authorize]
[Route("api/trade-management")]
public sealed class TradeManagementController(
    Mt5TradeManagementService trades,
    ILogger<TradeManagementController> logger) : ControllerBase
{
    /// <summary>读取账户摘要、当前持仓与挂单，以及服务端汇总的总手数和持仓浮盈。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>订单管理总览；未配置 MT5 MCP 时返回说明，MCP 调用失败时返回网关错误。</returns>
    [HttpGet("overview")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Overview(CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        try
        {
            TradeOverviewDto overview = await trades.GetOverviewAsync(owner, cancellationToken);
            return Ok(overview);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "读取订单管理总览失败，用户={UserName}", owner);
            return BadRequest(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            // MCP 传输与工具失败已在服务层以 LogError 记录完整异常链，此处只做结果转换。
            return StatusCode(StatusCodes.Status502BadGateway, new { error = exception.Message });
        }
    }

    /// <summary>平仓指定票号的单个持仓。</summary>
    /// <param name="input">品种与持仓票号。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>平仓反馈；参数无效时返回说明。</returns>
    [HttpPost("close")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Close(
        [FromBody] ClosePositionInput input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            await trades.ClosePositionAsync(owner, input.Symbol, input.PositionTicket, cancellationToken);
            return Ok(new { success = true, message = "平仓指令已发送。" });
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "平仓参数无效，用户={UserName}，票号={Ticket}", owner, input.PositionTicket);
            return BadRequest(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            // MCP 传输与工具失败已在服务层以 LogError 记录完整异常链，此处只做结果转换。
            return StatusCode(StatusCodes.Status502BadGateway, new { error = exception.Message });
        }
    }

    /// <summary>删除指定票号的挂单。</summary>
    /// <param name="input">品种与挂单票号。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>删单反馈；参数无效时返回说明。</returns>
    [HttpPost("delete-order")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> DeleteOrder(
        [FromBody] DeleteOrderInput input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            await trades.DeleteOrderAsync(owner, input.Symbol, input.OrderTicket, cancellationToken);
            return Ok(new { success = true, message = "挂单已删除。" });
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "删除挂单参数无效，用户={UserName}，票号={Ticket}", owner, input.OrderTicket);
            return BadRequest(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            // MCP 传输与工具失败已在服务层以 LogError 记录完整异常链，此处只做结果转换。
            return StatusCode(StatusCodes.Status502BadGateway, new { error = exception.Message });
        }
    }

    /// <summary>修改持仓或挂单的止盈止损；为空保持不变，0 清除该项。</summary>
    /// <param name="input">品种、票号、票号类型与可选的止盈止损。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>改单反馈；参数无效时返回说明。</returns>
    [HttpPost("modify-sl-tp")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> ModifySlTp(
        [FromBody] ModifySlTpInput input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            await trades.ModifySlTpAsync(
                owner,
                input.Symbol,
                input.Ticket,
                input.TicketKind,
                input.Sl,
                input.Tp,
                cancellationToken);
            return Ok(new { success = true, message = "止盈止损已设置。" });
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "修改止盈止损参数无效，用户={UserName}，票号={Ticket}", owner, input.Ticket);
            return BadRequest(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            // MCP 传输与工具失败已在服务层以 LogError 记录完整异常链，此处只做结果转换。
            return StatusCode(StatusCodes.Status502BadGateway, new { error = exception.Message });
        }
    }
}

/// <summary>平仓接口入参。</summary>
public sealed class ClosePositionInput
{
    /// <summary>获取或设置持仓品种。</summary>
    public string Symbol { get; set; } = "";

    /// <summary>获取或设置持仓票号，纯数字字符串。</summary>
    public string PositionTicket { get; set; } = "";
}

/// <summary>删除挂单接口入参。</summary>
public sealed class DeleteOrderInput
{
    /// <summary>获取或设置挂单品种。</summary>
    public string Symbol { get; set; } = "";

    /// <summary>获取或设置挂单票号，纯数字字符串。</summary>
    public string OrderTicket { get; set; } = "";
}

/// <summary>修改止盈止损接口入参。</summary>
public sealed class ModifySlTpInput
{
    /// <summary>获取或设置持仓或挂单品种。</summary>
    public string Symbol { get; set; } = "";

    /// <summary>获取或设置持仓或挂单票号，纯数字字符串。</summary>
    public string Ticket { get; set; } = "";

    /// <summary>获取或设置票号类型：position 表示持仓，order 表示挂单。</summary>
    public string TicketKind { get; set; } = "";

    /// <summary>获取或设置新止损价；为空保持不变，0 清除。</summary>
    public double? Sl { get; set; }

    /// <summary>获取或设置新止盈价；为空保持不变，0 清除。</summary>
    public double? Tp { get; set; }
}
