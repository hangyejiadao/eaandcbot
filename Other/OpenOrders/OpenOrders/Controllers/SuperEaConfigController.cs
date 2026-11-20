using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.Services;
using OpenOrders.Application.SuperEa;

namespace OpenOrders.Controllers;

/// <summary>提供当前用户 SuperEa 配置的读取、保存、导出与发送接口；配置形状与 SuperEa.dll 的 StrategySummary JSON 完全一致。</summary>
/// <param name="configs">SuperEa 配置的保存、组装、导出与发送服务。</param>
/// <param name="logger">记录参数校验异常及完整堆栈的诊断日志。</param>
[ApiController]
[Authorize]
[Route("api/superea-config")]
public sealed class SuperEaConfigController(
    SuperEaConfigService configs,
    ILogger<SuperEaConfigController> logger) : ControllerBase
{
    /// <summary>读取指定品种的完整配置（与 DLL 配置文件同形的 JSON）；尚未保存时返回与 WinForm 初始状态一致的默认配置。</summary>
    /// <param name="symbol">交易品种。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>完整配置的 JSON 文本；品种不合法时返回说明。</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetConfig(
        [FromQuery] string? symbol,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            Response.Headers.CacheControl = "no-store";
            StrategySummary summary = await configs.GetAsync(owner, symbol ?? "", cancellationToken);
            string json = SuperEaConfigJson.Serialize(summary);
            return Content(json, "application/json", Encoding.UTF8);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "读取 SuperEa 配置参数无效，用户={UserName}", owner);
            return BadRequest(new SuperEaConfigOperationDto(false, exception.Message));
        }
    }

    /// <summary>保存指定品种的完整配置：请求体为 {symbol, config}，config 为与 DLL 配置文件同形的 StrategySummary JSON。</summary>
    /// <param name="input">包含品种与完整配置的请求体。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保存反馈；参数无效时返回说明。</returns>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SaveConfig(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        string symbol = ReadSymbol(input);
        StrategySummary? config = ReadConfig(input);
        if (config == null)
        {
            return BadRequest(new SuperEaConfigOperationDto(false, "配置内容为空或格式不正确。"));
        }

        try
        {
            await configs.SaveAsync(owner, symbol, config, cancellationToken);
            return Ok(new SuperEaConfigOperationDto(true, $"品种 {symbol.Trim()} 的 SuperEa 配置已保存。"));
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "保存 SuperEa 配置参数无效，用户={UserName}，品种={Symbol}", owner, symbol);
            return BadRequest(new SuperEaConfigOperationDto(false, exception.Message));
        }
    }

    /// <summary>导出指定品种已保存的配置为 {品种}Config.json 下载：文件内容与 EA 启动时 SetInitJson 读入的文本一致，放入 MQL5\Libraries\SuperEa 并重启 EA 后生效。</summary>
    /// <param name="symbol">交易品种。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>配置文件下载；尚未保存时返回未找到。</returns>
    [HttpGet("export")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportConfig(
        [FromQuery] string? symbol,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            string? json = await configs.GetStoredJsonAsync(owner, symbol ?? "", cancellationToken);
            if (json == null)
            {
                return NotFound(new SuperEaConfigOperationDto(false, "该品种尚未保存 SuperEa 配置，无法导出。"));
            }

            string fileName = (symbol ?? "").Trim() + "Config.json";
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            return File(bytes, "application/json", fileName);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "导出 SuperEa 配置参数无效，用户={UserName}", owner);
            return BadRequest(new SuperEaConfigOperationDto(false, exception.Message));
        }
    }

    /// <summary>把指定品种已保存的配置经 WebSocket 发送到 EA 并等待其确认应答；发送失败或 EA 未确认时在反馈中写明原因。</summary>
    /// <param name="input">包含品种的请求体。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>发送结果反馈，含 EA 原始应答。</returns>
    [HttpPost("push")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> PushConfig(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        string symbol = ReadSymbol(input);
        try
        {
            SuperEaPushResultDto result = await configs.PushAsync(owner, symbol, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "发送 SuperEa 配置参数无效，用户={UserName}，品种={Symbol}", owner, symbol);
            return BadRequest(new SuperEaConfigOperationDto(false, exception.Message));
        }
    }

    /// <summary>把一条手动命令（买入、卖出、全部平仓、挂单、统一止盈）经 WebSocket 发送给 EA：命令名与参数先经白名单构造为 EA 路由文本，不接受页面直接指定路由。</summary>
    /// <param name="input">包含 command 与可选 argument 的请求体。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>发送结果反馈，含 EA 原始应答；命令不支持或参数不合法时返回说明。</returns>
    [HttpPost("command")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SendCommand(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        string command = ReadText(input, "command");
        string argument = ReadText(input, "argument");
        if (!SuperEaCommands.TryBuildCommandRequest(command, argument, out string request, out string error))
        {
            return BadRequest(new SuperEaConfigOperationDto(false, error));
        }

        SuperEaPushResultDto result = await configs.SendCommandAsync(owner, request, cancellationToken);
        return Ok(result);
    }

    /// <summary>向 EA 获取指定策略在图表上已画好的线：按画线类型与策略编号构造请求，EA 的应答即为线值文本，由页面写回对应画线字段。</summary>
    /// <param name="input">包含 line 与 strategyId 的请求体。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>发送结果反馈，EA 应答为获取到的线值；类型不支持或编号不合法时返回说明。</returns>
    [HttpPost("line")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CaptureLine(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        string line = ReadText(input, "line");
        long strategyId = ReadInt64(input, "strategyId");
        if (!SuperEaCommands.TryBuildLineRequest(line, strategyId, out string request, out string error))
        {
            return BadRequest(new SuperEaConfigOperationDto(false, error));
        }

        SuperEaPushResultDto result = await configs.SendCommandAsync(owner, request, cancellationToken);
        return Ok(result);
    }

    /// <summary>批量设置止盈止损：把指定品种、指定方向全部持仓的止盈价与止损价经 WebSocket 发给 EA 一次性统一修改；参数先经白名单构造为 EA 路由文本，止损价与止盈价至少填写一个，未填写的一项 EA 保持原值不改。</summary>
    /// <param name="input">包含 symbol、direction 与可选 stopLossPrice、takeProfitPrice 的请求体（价格为绝对价格）。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>发送结果反馈，含 EA 回告的匹配、成功与失败笔数；参数不合法时返回说明。</returns>
    [HttpPost("batch-tpsl")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> BatchTpSl(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        string symbol = ReadSymbol(input);
        string direction = ReadText(input, "direction");
        double? stopLossPrice = ReadNumber(input, "stopLossPrice");
        double? takeProfitPrice = ReadNumber(input, "takeProfitPrice");
        if (!SuperEaCommands.TryBuildBatchTpSlRequest(symbol, direction, stopLossPrice, takeProfitPrice, out string request, out string error))
        {
            return BadRequest(new SuperEaConfigOperationDto(false, error));
        }

        SuperEaPushResultDto result = await configs.SendBatchTpSlAsync(owner, request, cancellationToken);
        return Ok(result);
    }

    /// <summary>从请求体中读取指定名称的文本字段（不区分大小写）；缺失或不是文本时为空字符串。</summary>
    /// <param name="input">请求体 JSON。</param>
    /// <param name="name">字段名。</param>
    /// <returns>字段文本；缺失时为空字符串。</returns>
    private static string ReadText(JsonElement input, string name)
    {
        if (input.ValueKind != JsonValueKind.Object)
        {
            return "";
        }

        if (TryGetPropertyIgnoreCase(input, name, out JsonElement element) && element.ValueKind == JsonValueKind.String)
        {
            return element.GetString() ?? "";
        }

        return "";
    }

    /// <summary>从请求体中读取指定名称的整数值字段（不区分大小写）；缺失或不是整数时为 0。</summary>
    /// <param name="input">请求体 JSON。</param>
    /// <param name="name">字段名。</param>
    /// <returns>字段整数值；缺失时为 0。</returns>
    private static long ReadInt64(JsonElement input, string name)
    {
        if (input.ValueKind != JsonValueKind.Object)
        {
            return 0;
        }

        if (TryGetPropertyIgnoreCase(input, name, out JsonElement element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetInt64(out long value))
        {
            return value;
        }

        return 0;
    }

    /// <summary>从请求体中读取指定名称的数值字段（不区分大小写）；缺失、为 null 或不是数值时为 null，表示调用方未填写该项。</summary>
    /// <param name="input">请求体 JSON。</param>
    /// <param name="name">字段名。</param>
    /// <returns>字段数值；未填写时为 null。</returns>
    private static double? ReadNumber(JsonElement input, string name)
    {
        if (input.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (TryGetPropertyIgnoreCase(input, name, out JsonElement element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetDouble(out double value))
        {
            return value;
        }

        return null;
    }

    /// <summary>从请求体中读取品种字段（兼容 symbol 与 Symbol 两种写法）。</summary>
    /// <param name="input">请求体 JSON。</param>
    /// <returns>品种文本；缺失时为空字符串。</returns>
    private static string ReadSymbol(JsonElement input)
    {
        if (input.ValueKind != JsonValueKind.Object)
        {
            return "";
        }

        if (TryGetPropertyIgnoreCase(input, "symbol", out JsonElement element) && element.ValueKind == JsonValueKind.String)
        {
            return element.GetString() ?? "";
        }

        return "";
    }

    /// <summary>从请求体中读取 config 字段并以 DLL 的 Newtonsoft 口径解析为完整配置。</summary>
    /// <param name="input">请求体 JSON。</param>
    /// <returns>完整配置；缺失或解析失败时为 null。</returns>
    private static StrategySummary? ReadConfig(JsonElement input)
    {
        if (input.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!TryGetPropertyIgnoreCase(input, "config", out JsonElement element))
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return SuperEaConfigJson.Deserialize(element.GetRawText());
    }

    /// <summary>按不区分大小写的方式在 JSON 对象中查找属性。</summary>
    /// <param name="input">JSON 对象。</param>
    /// <param name="name">属性名。</param>
    /// <param name="value">找到的属性值。</param>
    /// <returns>找到时为 true。</returns>
    private static bool TryGetPropertyIgnoreCase(JsonElement input, string name, out JsonElement value)
    {
        foreach (JsonProperty property in input.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
