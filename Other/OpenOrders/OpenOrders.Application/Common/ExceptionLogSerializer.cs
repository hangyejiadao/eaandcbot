using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OpenOrders.Application.Common;

/// <summary>把异常及完整内部异常链转换为可查询、可审计的 JSON，并遮蔽常见凭证文本。</summary>
public static class ExceptionLogSerializer
{
    /// <summary>允许序列化的最大异常嵌套层级，避免异常图中的异常链无限展开。</summary>
    private const int MaximumDepth = 16;

    /// <summary>保留中文可读性且输出合法 JSON 的序列化选项。</summary>
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>识别消息、堆栈和异常数据中常见凭证赋值及认证头的规则。</summary>
    private static readonly Regex SensitiveTextPattern = new(
        @"(?i)(bearer\s+|(?:password|passwd|pwd|token|secret|api[_-]?key|authorization)\s*[=:]\s*)[^\s,;]+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>将最外层异常、全部内部异常、堆栈和异常数据序列化为单个 JSON 对象。</summary>
    /// <param name="exception">需要写入日志的异常。</param>
    /// <returns>字段名称稳定的紧凑 JSON；序列化意外失败时返回仅含类型和安全消息的降级 JSON。</returns>
    /// <exception cref="ArgumentNullException">异常参数为空时抛出。</exception>
    public static string Serialize(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        try
        {
            var visited = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
            JsonObject entry = CreateEntry(exception, 0, visited);
            return entry.ToJsonString(JsonOptions);
        }
        catch (Exception serializationException)
        {
            return new JsonObject
            {
                ["type"] = exception.GetType().FullName ?? exception.GetType().Name,
                ["message"] = Scrub(exception.Message),
                ["serializationError"] = Scrub(serializationException.Message)
            }.ToJsonString(JsonOptions);
        }
    }

    /// <summary>递归构造一个异常的 JSON 对象，并处理聚合异常、层级上限及循环引用。</summary>
    /// <param name="exception">当前层级异常。</param>
    /// <param name="depth">从零开始的嵌套深度。</param>
    /// <param name="visited">当前序列化路径上已经访问过的异常。</param>
    /// <returns>可继续嵌套或直接序列化的异常 JSON。</returns>
    private static JsonObject CreateEntry(Exception exception, int depth, HashSet<Exception> visited)
    {
        var entry = new JsonObject
        {
            ["type"] = exception.GetType().FullName ?? exception.GetType().Name,
            ["message"] = Scrub(exception.Message),
            ["source"] = ScrubNullable(exception.Source),
            ["stackTrace"] = ScrubNullable(exception.StackTrace),
            ["hResult"] = exception.HResult,
            ["helpLink"] = ScrubNullable(exception.HelpLink),
            ["targetSite"] = ScrubNullable(exception.TargetSite?.ToString())
        };
        if (!visited.Add(exception))
        {
            entry["truncated"] = true;
            entry["message"] = "[检测到循环异常引用，已停止展开]";
            entry["innerExceptions"] = new JsonArray();
            return entry;
        }
        if (depth >= MaximumDepth)
        {
            entry["truncated"] = true;
            entry["innerExceptions"] = new JsonArray();
            return entry;
        }

        var data = new JsonObject();
        foreach (object key in exception.Data.Keys)
        {
            string name = Convert.ToString(key, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
            data[name] = IsSensitive(name) ? "[已脱敏]" : ReadDataValue(exception.Data[key]);
        }
        entry["data"] = data;

        var innerExceptions = new JsonArray();
        if (exception is AggregateException aggregateException)
        {
            foreach (Exception innerException in aggregateException.InnerExceptions)
            {
                innerExceptions.Add(CreateEntry(innerException, depth + 1, visited));
            }
        }
        else if (exception.InnerException != null)
        {
            innerExceptions.Add(CreateEntry(exception.InnerException, depth + 1, visited));
        }
        entry["innerExceptions"] = innerExceptions;
        return entry;
    }

    /// <summary>读取异常数据结构中的单个值，并保证不可序列化的自定义对象不会中断日志写入。</summary>
    /// <param name="value">异常数据字典中的值。</param>
    /// <returns>脱敏后的字符串值；空值保持 JSON null。</returns>
    private static string? ReadDataValue(object? value)
    {
        if (value == null)
        {
            return null;
        }
        try
        {
            return Scrub(value.ToString() ?? value.GetType().FullName ?? string.Empty);
        }
        catch (Exception)
        {
            return "[异常数据值无法读取]";
        }
    }

    /// <summary>判断异常数据字段名是否表示凭证、密码或认证信息。</summary>
    /// <param name="name">异常数据字段名。</param>
    /// <returns>属于敏感字段时返回真。</returns>
    private static bool IsSensitive(string name)
    {
        return Regex.IsMatch(
            name,
            "password|passwd|pwd|token|secret|authorization|cookie|api.?key|credential|密码",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    /// <summary>遮蔽一段诊断文本中的认证头和常见凭证赋值。</summary>
    /// <param name="text">原始诊断文本。</param>
    /// <returns>敏感值替换为占位符的文本。</returns>
    private static string Scrub(string text)
    {
        return SensitiveTextPattern.Replace(text, "$1[已脱敏]");
    }

    /// <summary>对可空诊断文本执行相同的凭证遮蔽。</summary>
    /// <param name="text">可空诊断文本。</param>
    /// <returns>原样保留的空值或脱敏后的非空文本。</returns>
    private static string? ScrubNullable(string? text)
    {
        return text == null ? null : Scrub(text);
    }
}