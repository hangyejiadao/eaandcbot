using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Diagnostics;
using OpenOrders.Application.Common;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>记录所有入站 HTTP 请求，使用独立数据库上下文避免业务保存失败影响日志。</summary>
/// <param name="next">后续请求管道。</param>
/// <param name="logger">日志持久化失败时的备用诊断输出。</param>
public sealed class RequestLogMiddleware(RequestDelegate next, ILogger<RequestLogMiddleware> logger)
{
    /// <summary>参数文本的最大字符数，超过上限明确标记。</summary>
    private const int ParameterLimit = 32768;

    /// <summary>采集参数并记录未处理异常或页面主动报告的安全失败原因，异常仍交给原管道处理。</summary>
    /// <param name="context">当前 HTTP 上下文。</param>
    /// <returns>请求处理与日志保存任务。</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        var started = Stopwatch.StartNew();
        string traceId = Activity.Current?.TraceId.ToHexString() ?? context.TraceIdentifier;
        if (string.IsNullOrWhiteSpace(traceId))
        {
            traceId = context.TraceIdentifier;
        }
        context.TraceIdentifier = traceId;
        using IDisposable? loggerTraceScope = logger.BeginScope(new Dictionary<string, object> { ["TraceId"] = traceId });
        var record = new RequestLog
        {
            CreatedUtc = DateTime.UtcNow,
            TraceId = traceId,
            Method = context.Request.Method,
            Path = context.Request.PathBase + context.Request.Path,
            RemoteIp = context.Connection.RemoteIpAddress?.ToString()
        };
        Exception? failure = null;
        try
        {
            record.Parameters = await ReadParametersAsync(context.Request);
            await next(context);
        }
        catch (Exception exception)
        {
            failure = exception;
            logger.LogError(
                exception,
                "请求处理异常，TraceId={TraceId}，方法={Method}，路径={Path}",
                record.TraceId,
                record.Method,
                record.Path);
            throw;
        }
        finally
        {
            failure ??= context.Features.Get<IExceptionHandlerFeature>()?.Error;
            var handled = context.Features.Get<HandledRequestError>();
            record.StatusCode = failure != null && context.Response.StatusCode < 400
                ? StatusCodes.Status500InternalServerError : context.Response.StatusCode;
            record.ElapsedMilliseconds = started.ElapsedMilliseconds;
            record.UserName = context.User.Identity?.IsAuthenticated == true ? context.User.Identity.Name : null;
            record.ExceptionType = failure?.GetType().FullName ?? handled?.Type;
            record.ExceptionMessage = failure != null ? Scrub(string.Join("\n", EnumerateMessages(failure)))
                : handled == null ? null : Scrub(handled.Message);
            record.ExceptionStackTrace = failure?.StackTrace == null ? null : Scrub(failure.StackTrace);
            record.ExceptionJson = failure == null ? null : ExceptionLogSerializer.Serialize(failure);
            try
            {
                await using var scope = context.RequestServices.CreateAsyncScope();
                var database = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
                database.RequestLogs.Add(record);
                await database.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception saveError)
            {
                logger.LogError(saveError, "请求日志保存失败，TraceId={TraceId}", record.TraceId);
            }
        }
    }

    /// <summary>读取查询、JSON 和表单参数，恢复正文位置并限制读取量，不记录原始正文或文件内容。</summary>
    /// <param name="request">当前请求。</param>
    /// <returns>脱敏后的参数 JSON。</returns>
    private async Task<string> ReadParametersAsync(HttpRequest request)
    {
        var result = new JsonObject();
        try
        {
            result["query"] = JsonSerializer.SerializeToNode(request.Query.ToDictionary(
                pair => pair.Key, pair => Sensitive(pair.Key) ? "[已脱敏]" : pair.Value.ToString()));
            if (request.ContentLength == 0 || request.Body == Stream.Null)
            {
                var queryText = result.ToJsonString();
                return queryText.Length <= ParameterLimit ? queryText : "[脱敏参数超过 32768 字符，未记录]";
            }
            request.EnableBuffering();
            try
            {
                using var reader = new StreamReader(request.Body, Encoding.UTF8, true, 4096, leaveOpen: true);
                var buffer = new char[ParameterLimit + 1];
                var length = await reader.ReadBlockAsync(buffer.AsMemory(), request.HttpContext.RequestAborted);
                if (length > ParameterLimit)
                {
                    result["body"] = "[参数超过 32768 字符，未记录正文]";
                }
                else if (request.ContentType?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true)
                {
                    var json = JsonNode.Parse(new string(buffer, 0, length));
                    Redact(json);
                    result["body"] = json;
                }
                else if (request.ContentType?.StartsWith("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase) == true)
                {
                    var form = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new string(buffer, 0, length));
                    result["form"] = JsonSerializer.SerializeToNode(form.ToDictionary(
                        pair => pair.Key, pair => Sensitive(pair.Key) ? "[已脱敏]" : pair.Value.ToString()));
                }
                else if (length > 0)
                {
                    result["body"] = "[非 JSON/表单正文，未记录内容]";
                }
            }
            finally
            {
                request.Body.Position = 0;
            }
        }
        catch (Exception exception) when (exception is JsonException or IOException or InvalidDataException)
        {
            logger.LogError(exception, "请求参数采集失败，TraceId={TraceId}", request.HttpContext.TraceIdentifier);
            result["captureStatus"] = "参数不可解析或读取失败，未记录原始正文";
        }
        var text = result.ToJsonString();
        return text.Length <= ParameterLimit ? text : "[脱敏参数超过 32768 字符，未记录]";
    }

    /// <summary>判断参数名称是否包含凭证、密码、二维码或手机配对码标识。</summary>
    /// <param name="name">参数名称。</param>
    /// <returns>敏感参数返回真。</returns>
    private static bool Sensitive(string name)
    {
        return Regex.IsMatch(name, "password|passwd|pwd|token|secret|authorization|cookie|api.?key|credential|verify.?code|qrcode|密码", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    /// <summary>递归脱敏 JSON 对象和数组中的敏感字段。</summary>
    /// <param name="node">待处理的 JSON 节点。</param>
    private static void Redact(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            foreach (var key in obj.Select(pair => pair.Key).ToArray())
            {
                if (Sensitive(key))
                {
                    obj[key] = "[已脱敏]";
                }
                else
                {
                    Redact(obj[key]);
                }
            }
        }
        else if (node is JsonArray array)
        {
            foreach (var item in array)
            {
                Redact(item);
            }
        }
    }

    /// <summary>枚举异常链中的诊断文本。</summary>
    /// <param name="exception">最外层异常。</param>
    /// <returns>各层异常的信息。</returns>
    private static IEnumerable<string> EnumerateMessages(Exception exception)
    {
        for (Exception? current = exception; current != null; current = current.InnerException)
        {
            yield return current.Message;
        }
    }

    /// <summary>遮蔽诊断文本中常见的凭证赋值和认证头。</summary>
    /// <param name="text">异常诊断文本。</param>
    /// <returns>经过脱敏的文本。</returns>
    private static string Scrub(string text)
    {
        return Regex.Replace(text, @"(?i)(bearer\s+|(?:password|token|secret|api[_-]?key)\s*[=:]\s*)[^\s,;]+", "$1[已脱敏]");
    }
}
