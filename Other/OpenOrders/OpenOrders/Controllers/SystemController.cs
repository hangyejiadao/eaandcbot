using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.Services;

namespace OpenOrders.Controllers;

/// <summary>提供 API 健康状态、发布版本信息与服务器信息。</summary>
/// <param name="environment">当前 API 的宿主环境。</param>
/// <param name="serverInfo">采集服务器硬件与系统信息的服务。</param>
public sealed class SystemController(IWebHostEnvironment environment, ServerInfoService serverInfo) : ControllerBase
{
    /// <summary>检查 API 进程是否可用。</summary>
    /// <returns>包含状态和 UTC 时间的健康响应。</returns>
    [HttpGet("api/system/health")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetHealth()
    {
        return Ok(new
        {
            status = "ok",
            timestampUtc = DateTime.UtcNow
        });
    }

    /// <summary>读取发布包中的版本说明文件。</summary>
    /// <param name="cancellationToken">取消文件读取的标记。</param>
    /// <returns>纯文本版本信息；文件不存在时返回未找到。</returns>
    [HttpGet("api/system/version")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetVersion(CancellationToken cancellationToken)
    {
        string releaseLogPath = Path.Combine(environment.ContentRootPath, "release.log");
        if (!System.IO.File.Exists(releaseLogPath))
        {
            return NotFound(new { message = "Release log is unavailable." });
        }

        string releaseLog = await System.IO.File.ReadAllTextAsync(releaseLogPath, cancellationToken);
        return Content(releaseLog, "text/plain; charset=utf-8");
    }

    /// <summary>采集运行本网站的服务器的硬件与系统信息快照（CPU、内存、磁盘等），供服务器信息页展示。</summary>
    /// <param name="cancellationToken">取消采集的标记。</param>
    /// <returns>服务器信息快照。</returns>
    [HttpGet("api/system/server-info")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetServerInfo(CancellationToken cancellationToken)
    {
        ServerInfoDto info = await serverInfo.GetServerInfoAsync(cancellationToken);
        return Ok(info);
    }
}
