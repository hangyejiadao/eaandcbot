using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.Common;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Common;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Logging;

namespace OpenOrders.Controllers;

/// <summary>
/// 把应用日志以 MCP（Model Context Protocol，Streamable HTTP）协议只读暴露给 AI Agent，
/// 让 Agent 能自行检索异常日志并读取完整异常详情，不再依赖人工复制粘贴日志。
/// 仅允许本机回环访问，或携带访问令牌的 Bearer 请求访问；令牌与启用开关在
/// 「日志 MCP 配置」页维护（存数据库，改完即时生效），页面从未保存过时回退到配置项 Mcp:LogAccessToken。
/// </summary>
/// <param name="logQuery">应用日志查询服务。</param>
/// <param name="configuration">应用配置，用于读取兜底的 MCP 访问令牌。</param>
/// <param name="database">主数据库上下文，用于读取日志 MCP 访问设置。</param>
/// <param name="logger">当前控制器日志。</param>
[ApiController]
[Route("mcp/logs")]
public sealed class LogMcpController(
    SerilogQueryService logQuery,
    IConfiguration configuration,
    OpenOrdersDbContext database,
    ILogger<LogMcpController> logger) : ControllerBase
{
    /// <summary>搜索结果中单条日志消息的预览长度上限，完整内容通过详情工具读取。</summary>
    private const int MessagePreviewLength = 600;

    /// <summary>详情中消息正文的长度上限，超出部分截断并注明。</summary>
    private const int DetailMessageLength = 20000;

    /// <summary>详情中异常 JSON 的长度上限，超出部分截断并注明。</summary>
    private const int DetailExceptionLength = 60000;

    /// <summary>详情中结构化属性 JSON 的长度上限，超出部分截断并注明。</summary>
    private const int DetailPropertiesLength = 5000;

    /// <summary>本服务端声明的 MCP 协议版本，与站内 MCP 客户端保持一致。</summary>
    private const string ProtocolVersion = "2025-06-18";

    /// <summary>
    /// 接收 MCP 的 JSON-RPC 请求，按方法分发初始化、工具列表和工具调用；通知类消息无响应体。
    /// </summary>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>JSON-RPC 响应、通知的 202，或未授权时的 401。</returns>
    [HttpPost]
    public async Task<IActionResult> PostAsync(CancellationToken cancellationToken)
    {
        if (!await IsAuthorizedAsync(cancellationToken))
        {
            return Unauthorized();
        }

        JsonObject? request;
        try
        {
            JsonNode? node = await JsonNode.ParseAsync(Request.Body, cancellationToken: cancellationToken);
            request = node as JsonObject;
        }
        catch (System.Text.Json.JsonException exception)
        {
            logger.LogError(exception, "MCP 日志接口收到无法解析的 JSON 请求");
            return JsonRpcError(null, -32700, "请求体不是有效的 JSON。");
        }

        if (request is null)
        {
            return JsonRpcError(null, -32600, "请求必须是 JSON-RPC 对象。");
        }

        string method = request["method"]?.GetValue<string>() ?? string.Empty;
        JsonNode? id = request["id"]?.DeepClone();
        if (id is null)
        {
            return StatusCode(StatusCodes.Status202Accepted);
        }

        JsonObject? parameters = request["params"] as JsonObject;
        switch (method)
        {
            case "initialize":
                Response.Headers["Mcp-Session-Id"] = Guid.NewGuid().ToString("N");
                return JsonRpcResult(id, BuildInitializeResult(parameters));
            case "ping":
                return JsonRpcResult(id, new JsonObject());
            case "tools/list":
                return JsonRpcResult(id, BuildToolsList());
            case "tools/call":
                JsonObject callResult = await CallToolAsync(parameters, cancellationToken);
                return JsonRpcResult(id, callResult);
            default:
                return JsonRpcError(id, -32601, $"不支持的方法：{method}");
        }
    }

    /// <summary>
    /// 本服务端不提供服务端主动推送的 SSE 通道，GET 直接返回 405。
    /// </summary>
    /// <returns>固定为 405 的结果。</returns>
    [HttpGet]
    public IActionResult Get()
    {
        return StatusCode(StatusCodes.Status405MethodNotAllowed);
    }

    /// <summary>
    /// 校验访问来源：回环地址直接放行；其他来源必须携带与设置一致的 Bearer 令牌，
    /// 且配置页的远程访问开关处于开启状态。设置以数据库为准（配置页维护），
    /// 数据库从未保存过设置时回退到配置项 Mcp:LogAccessToken（视为已启用）。
    /// </summary>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>允许访问时返回 <see langword="true"/>。</returns>
    private async Task<bool> IsAuthorizedAsync(CancellationToken cancellationToken)
    {
        IPAddress? remote = HttpContext.Connection.RemoteIpAddress;
        if (remote is not null)
        {
            IPAddress address = remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote;
            if (IPAddress.IsLoopback(address))
            {
                return true;
            }
        }

        LogMcpSettings.Current settings = await LogMcpSettings.GetAsync(database, cancellationToken);
        string configured;
        if (settings.HasRow)
        {
            if (!settings.Enabled)
            {
                return false;
            }

            configured = settings.AccessToken;
        }
        else
        {
            configured = configuration["Mcp:LogAccessToken"] ?? string.Empty;
        }

        if (string.IsNullOrWhiteSpace(configured))
        {
            return false;
        }

        string expected = "Bearer " + configured.Trim();
        string actual = Request.Headers.Authorization.ToString();
        return string.Equals(actual, expected, StringComparison.Ordinal);
    }

    /// <summary>
    /// 构造 initialize 方法的响应，声明工具能力与服务端信息。
    /// </summary>
    /// <param name="parameters">客户端传来的初始化参数，可为空。</param>
    /// <returns>初始化结果对象。</returns>
    private static JsonObject BuildInitializeResult(JsonObject? parameters)
    {
        string requested = parameters?["protocolVersion"]?.GetValue<string>() ?? ProtocolVersion;
        var result = new JsonObject
        {
            ["protocolVersion"] = requested,
            ["capabilities"] = new JsonObject
            {
                ["tools"] = new JsonObject()
            },
            ["serverInfo"] = new JsonObject
            {
                ["name"] = "OpenOrders.Logs",
                ["version"] = "1.0"
            }
        };
        return result;
    }

    /// <summary>
    /// 构造 tools/list 的响应，声明日志搜索与日志详情两个只读工具及其参数结构。
    /// </summary>
    /// <returns>工具列表结果对象。</returns>
    private static JsonObject BuildToolsList()
    {
        var searchTool = new JsonObject
        {
            ["name"] = "search_logs",
            ["description"] = "按上海日期、等级、关键字、TraceId 检索 OpenOrders 应用日志（含异常日志），按时间倒序返回分页结果；单条消息只给预览，完整异常请再用 get_log_detail 按编号读取。",
            ["inputSchema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["startDate"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "起始日期（上海时区，格式 yyyy-MM-dd），可省略"
                    },
                    ["endDate"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "结束日期（上海时区，格式 yyyy-MM-dd），可省略"
                    },
                    ["level"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "日志等级：Verbose、Debug、Information、Warning、Error、Fatal，可省略"
                    },
                    ["search"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "在消息、异常和属性中匹配的关键字，可省略"
                    },
                    ["traceId"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "精确 TraceId，可省略"
                    },
                    ["exceptionsOnly"] = new JsonObject
                    {
                        ["type"] = "boolean",
                        ["description"] = "是否只看带异常的日志，默认 false；排查报错时建议 true"
                    },
                    ["pageNumber"] = new JsonObject
                    {
                        ["type"] = "integer",
                        ["description"] = "页码，从 1 开始，默认 1"
                    },
                    ["pageSize"] = new JsonObject
                    {
                        ["type"] = "integer",
                        ["description"] = "每页条数，1–100，默认 20"
                    }
                }
            }
        };
        var detailTool = new JsonObject
        {
            ["name"] = "get_log_detail",
            ["description"] = "按日志编号读取单条日志的完整内容，包括渲染消息、结构化属性和完整异常 JSON（类型、消息、内部异常链与堆栈）。编号来自 search_logs 的返回。",
            ["inputSchema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["id"] = new JsonObject
                    {
                        ["type"] = "integer",
                        ["description"] = "日志编号"
                    }
                },
                ["required"] = new JsonArray("id")
            }
        };
        var result = new JsonObject
        {
            ["tools"] = new JsonArray(searchTool, detailTool)
        };
        return result;
    }

    /// <summary>
    /// 按工具名分发调用，把结果包装成 MCP 的文本内容结构；业务校验失败时返回 isError 文本而不是抛异常。
    /// </summary>
    /// <param name="parameters">tools/call 的参数，包含 name 与 arguments。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>MCP 工具调用结果对象。</returns>
    private async Task<JsonObject> CallToolAsync(JsonObject? parameters, CancellationToken cancellationToken)
    {
        string name = parameters?["name"]?.GetValue<string>() ?? string.Empty;
        JsonObject arguments = parameters?["arguments"] as JsonObject ?? new JsonObject();
        try
        {
            string text;
            switch (name)
            {
                case "search_logs":
                    text = await SearchLogsAsync(arguments, cancellationToken);
                    break;
                case "get_log_detail":
                    text = await GetLogDetailAsync(arguments, cancellationToken);
                    break;
                default:
                    return ToolError($"未知工具：{name}");
            }

            return ToolText(text, false);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "MCP 日志工具参数无效，工具={ToolName}", name);
            return ToolError(exception.Message);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "MCP 日志工具执行失败，工具={ToolName}", name);
            return ToolError("日志查询执行失败，请稍后重试。");
        }
    }

    /// <summary>
    /// 执行日志搜索工具：解析可选筛选条件后调用日志查询服务，输出总数与每条的预览信息。
    /// </summary>
    /// <param name="arguments">工具参数。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>JSON 文本形式的搜索结果。</returns>
    /// <exception cref="ArgumentException">日期格式无效时抛出。</exception>
    private async Task<string> SearchLogsAsync(JsonObject arguments, CancellationToken cancellationToken)
    {
        DateOnly? startDate = ParseDate(arguments, "startDate");
        DateOnly? endDate = ParseDate(arguments, "endDate");
        string? level = GetString(arguments, "level");
        string? search = GetString(arguments, "search");
        string? traceId = GetString(arguments, "traceId");
        bool exceptionsOnly = GetBoolean(arguments, "exceptionsOnly", false);
        int pageNumber = GetInteger(arguments, "pageNumber", 1);
        int pageSize = GetInteger(arguments, "pageSize", 20);
        PagedResult<SerilogEntry> page = await logQuery.GetPageAsync(
            startDate,
            endDate,
            traceId,
            level,
            search,
            exceptionsOnly,
            pageNumber,
            pageSize,
            cancellationToken);
        var items = new JsonArray();
        foreach (SerilogEntry entry in page.Items)
        {
            var item = new JsonObject
            {
                ["id"] = entry.Id,
                ["timeShanghai"] = FormatShanghai(entry.TimestampUtc),
                ["level"] = entry.Level,
                ["message"] = Truncate(entry.Message, MessagePreviewLength),
                ["traceId"] = entry.TraceId,
                ["hasException"] = !string.IsNullOrEmpty(entry.Exception)
            };
            items.Add(item);
        }

        var result = new JsonObject
        {
            ["total"] = page.TotalCount,
            ["pageNumber"] = page.PageNumber,
            ["pageSize"] = page.PageSize,
            ["items"] = items
        };
        return result.ToJsonString();
    }

    /// <summary>
    /// 执行日志详情工具：按编号读取完整日志，超长字段截断并注明，避免一次撑爆 Agent 上下文。
    /// </summary>
    /// <param name="arguments">工具参数，必须包含 id。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>JSON 文本形式的日志详情；编号不存在时返回说明文本。</returns>
    /// <exception cref="ArgumentException">缺少有效 id 时抛出。</exception>
    private async Task<string> GetLogDetailAsync(JsonObject arguments, CancellationToken cancellationToken)
    {
        long id = GetLong(arguments, "id");
        if (id <= 0)
        {
            throw new ArgumentException("参数 id 必须是 search_logs 返回的正整数日志编号。");
        }

        SerilogEntry? entry = await logQuery.GetByIdAsync(id, cancellationToken);
        if (entry is null)
        {
            return $"未找到编号为 {id} 的日志（可能已被日志清理任务删除）。";
        }

        var result = new JsonObject
        {
            ["id"] = entry.Id,
            ["timeShanghai"] = FormatShanghai(entry.TimestampUtc),
            ["level"] = entry.Level,
            ["messageTemplate"] = entry.MessageTemplate,
            ["message"] = Truncate(entry.Message, DetailMessageLength),
            ["exception"] = Truncate(entry.Exception, DetailExceptionLength),
            ["properties"] = Truncate(entry.Properties, DetailPropertiesLength),
            ["traceId"] = entry.TraceId,
            ["spanId"] = entry.SpanId
        };
        return result.ToJsonString();
    }

    /// <summary>
    /// 把 UTC 时间按上海时区格式化为可读文本。
    /// </summary>
    /// <param name="timestampUtc">UTC 时间。</param>
    /// <returns>上海时区的 yyyy-MM-dd HH:mm:ss 文本。</returns>
    private static string FormatShanghai(DateTime timestampUtc)
    {
        DateTime shanghai = timestampUtc + ChinaTime.Offset;
        return shanghai.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 把文本截断到指定长度，超出时追加截断说明；空值原样返回。
    /// </summary>
    /// <param name="value">原始文本，可为空。</param>
    /// <param name="maxLength">最大保留长度。</param>
    /// <returns>截断后的文本；未超出时返回原文。</returns>
    private static string? Truncate(string? value, int maxLength)
    {
        if (value is null || value.Length <= maxLength)
        {
            return value;
        }

        return value[..maxLength] + "…（已截断）";
    }

    /// <summary>
    /// 从工具参数中读取字符串值，空白视为未提供。
    /// </summary>
    /// <param name="arguments">工具参数对象。</param>
    /// <param name="name">参数名。</param>
    /// <returns>参数文本；缺失或空白时返回 <see langword="null"/>。</returns>
    private static string? GetString(JsonObject arguments, string name)
    {
        string? value = arguments[name]?.GetValue<string>();
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>
    /// 从工具参数中读取布尔值。
    /// </summary>
    /// <param name="arguments">工具参数对象。</param>
    /// <param name="name">参数名。</param>
    /// <param name="fallback">缺失时的默认值。</param>
    /// <returns>参数布尔值或默认值。</returns>
    private static bool GetBoolean(JsonObject arguments, string name, bool fallback)
    {
        JsonNode? node = arguments[name];
        if (node is null)
        {
            return fallback;
        }

        return node.GetValue<bool>();
    }

    /// <summary>
    /// 从工具参数中读取整数值。
    /// </summary>
    /// <param name="arguments">工具参数对象。</param>
    /// <param name="name">参数名。</param>
    /// <param name="fallback">缺失时的默认值。</param>
    /// <returns>参数整数值或默认值。</returns>
    private static int GetInteger(JsonObject arguments, string name, int fallback)
    {
        JsonNode? node = arguments[name];
        if (node is null)
        {
            return fallback;
        }

        return node.GetValue<int>();
    }

    /// <summary>
    /// 从工具参数中读取长整数值。
    /// </summary>
    /// <param name="arguments">工具参数对象。</param>
    /// <param name="name">参数名。</param>
    /// <returns>参数长整数值；缺失时返回 0。</returns>
    private static long GetLong(JsonObject arguments, string name)
    {
        JsonNode? node = arguments[name];
        if (node is null)
        {
            return 0;
        }

        return node.GetValue<long>();
    }

    /// <summary>
    /// 从工具参数中解析 yyyy-MM-dd 日期参数。
    /// </summary>
    /// <param name="arguments">工具参数对象。</param>
    /// <param name="name">参数名。</param>
    /// <returns>解析出的日期；未提供时返回 <see langword="null"/>。</returns>
    /// <exception cref="ArgumentException">日期格式无效时抛出。</exception>
    private static DateOnly? ParseDate(JsonObject arguments, string name)
    {
        string? value = GetString(arguments, name);
        if (value is null)
        {
            return null;
        }

        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
        {
            throw new ArgumentException($"参数 {name} 必须是 yyyy-MM-dd 格式的日期。");
        }

        return date;
    }

    /// <summary>
    /// 把文本包装为 MCP 工具调用的正常或错误结果。
    /// </summary>
    /// <param name="text">结果文本。</param>
    /// <param name="isError">是否为错误结果。</param>
    /// <returns>MCP 工具结果对象。</returns>
    private static JsonObject ToolText(string text, bool isError)
    {
        var content = new JsonObject
        {
            ["type"] = "text",
            ["text"] = text
        };
        var result = new JsonObject
        {
            ["content"] = new JsonArray(content),
            ["isError"] = isError
        };
        return result;
    }

    /// <summary>
    /// 把错误说明包装为 MCP 工具调用的错误结果。
    /// </summary>
    /// <param name="message">错误说明。</param>
    /// <returns>MCP 工具结果对象。</returns>
    private static JsonObject ToolError(string message)
    {
        return ToolText(message, true);
    }

    /// <summary>
    /// 构造 JSON-RPC 成功响应并以 JSON 内容返回。
    /// </summary>
    /// <param name="id">请求编号，原样回传。</param>
    /// <param name="result">结果对象。</param>
    /// <returns>JSON 响应结果。</returns>
    private IActionResult JsonRpcResult(JsonNode? id, JsonObject result)
    {
        var payload = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id?.DeepClone(),
            ["result"] = result
        };
        return Content(payload.ToJsonString(), "application/json", Encoding.UTF8);
    }

    /// <summary>
    /// 构造 JSON-RPC 错误响应并以 JSON 内容返回。
    /// </summary>
    /// <param name="id">请求编号，原样回传，可为空。</param>
    /// <param name="code">JSON-RPC 错误码。</param>
    /// <param name="message">错误说明。</param>
    /// <returns>JSON 响应结果。</returns>
    private IActionResult JsonRpcError(JsonNode? id, int code, string message)
    {
        var error = new JsonObject
        {
            ["code"] = code,
            ["message"] = message
        };
        var payload = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id?.DeepClone(),
            ["error"] = error
        };
        return Content(payload.ToJsonString(), "application/json", Encoding.UTF8);
    }
}
