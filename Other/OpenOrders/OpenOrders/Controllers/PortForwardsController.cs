using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.PortForwards;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;

namespace OpenOrders.Controllers;

/// <summary>提供当前用户 TCP 端口转发规则的配置接口，保存后立即同步转发引擎的实际监听。</summary>
/// <param name="forwards">规则校验与保存服务。</param>
/// <param name="runtime">按规则维护监听的转发引擎。</param>
/// <param name="logger">记录参数校验异常及完整堆栈的诊断日志。</param>
[ApiController]
[Authorize]
[Route("api/port-forwards")]
public sealed class PortForwardsController(
    PortForwardService forwards,
    PortForwardRuntime runtime,
    ILogger<PortForwardsController> logger) : ControllerBase
{
    /// <summary>读取当前用户的全部转发规则，并合并转发引擎的实时监听状态。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>带监听状态、活跃连接数与累计流量的规则列表。</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetList(CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        IReadOnlyList<PortForwardRule> rules = await forwards.ListAsync(owner, cancellationToken);
        return Ok(rules.Select(Map).ToArray());
    }

    /// <summary>新增当前用户的一条转发规则，保存成功后立即按最新规则同步监听。</summary>
    /// <param name="input">规则名称、监听端口、目标主机端口与启用状态。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>创建反馈和新规则编号；参数无效时返回说明。</returns>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] PortForwardRuleInputDto input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            PortForwardRule rule = await forwards.CreateAsync(owner, input, cancellationToken);
            await runtime.SyncAsync(cancellationToken);
            return Ok(new PortForwardOperationDto(true, $"端口转发「{rule.Name}」已创建。", rule.Id));
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "创建端口转发规则参数无效，用户={UserName}", owner);
            return BadRequest(new PortForwardOperationDto(false, exception.Message, null));
        }
    }

    /// <summary>修改当前用户的一条转发规则，保存成功后立即按最新规则同步监听。</summary>
    /// <param name="id">规则编号。</param>
    /// <param name="input">新的规则内容。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>修改反馈；规则不存在或无权访问时返回未找到。</returns>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] PortForwardRuleInputDto input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            PortForwardRule? rule = await forwards.UpdateAsync(owner, id, input, cancellationToken);
            if (rule == null)
            {
                return NotFound(new PortForwardOperationDto(false, "规则不存在或没有访问权限。", null));
            }

            await runtime.SyncAsync(cancellationToken);
            return Ok(new PortForwardOperationDto(true, $"端口转发「{rule.Name}」已保存。", rule.Id));
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "修改端口转发规则参数无效，用户={UserName}，规则编号={RuleId}", owner, id);
            return BadRequest(new PortForwardOperationDto(false, exception.Message, null));
        }
    }

    /// <summary>删除当前用户的一条转发规则，并立即停止对应监听。</summary>
    /// <param name="id">规则编号。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>删除反馈；规则不存在或无权访问时返回未找到。</returns>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        bool deleted = await forwards.DeleteAsync(owner, id, cancellationToken);
        if (!deleted)
        {
            return NotFound(new PortForwardOperationDto(false, "规则不存在或没有访问权限。", null));
        }

        await runtime.SyncAsync(cancellationToken);
        return Ok(new PortForwardOperationDto(true, "端口转发规则已删除。", id));
    }

    /// <summary>把规则实体与运行状态合并为列表项。</summary>
    /// <param name="rule">转发规则实体。</param>
    /// <returns>包含监听状态和连接计数的列表项。</returns>
    private PortForwardRuleDto Map(PortForwardRule rule)
    {
        PortForwardRuntimeStatus status = runtime.GetStatus(rule.Id);
        return new PortForwardRuleDto
        {
            Id = rule.Id,
            Name = rule.Name,
            ListenPort = rule.ListenPort,
            TargetHost = rule.TargetHost,
            TargetPort = rule.TargetPort,
            Enabled = rule.Enabled,
            Remark = rule.Remark,
            CreatedUtc = rule.CreatedUtc,
            UpdatedUtc = rule.UpdatedUtc,
            IsListening = status.IsListening,
            ActiveConnections = status.ActiveConnections,
            TotalConnections = status.TotalConnections,
            BytesTransferred = status.BytesTransferred,
            LastError = status.LastError
        };
    }
}
