using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.Common;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using Serilog.Core;
using Serilog.Debugging;
using Serilog.Events;
using Serilog.Formatting.Json;

namespace OpenOrders.Logging;

/// <summary>
/// 将 Serilog 事件通过 EF Core 写入应用日志存储，保留消息模板、结构化属性、异常链和跟踪标识。
/// </summary>
/// <param name="options">用于为每次同步写入创建日志数据库上下文的 EF Core 选项。</param>
public sealed class EfCoreApplicationLogSink(DbContextOptions<ApplicationLogDbContext> options) : ILogEventSink, Serilog.Sinks.PeriodicBatching.IBatchedLogEventSink
{
    /// <summary>
    /// 把结构化属性值输出为合法 JSON。
    /// </summary>
    private static readonly JsonValueFormatter JsonValueFormatter = new();

    /// <summary>
    /// 串行化同一进程内的日志写入，避免多个请求同时写入时争用数据库。
    /// </summary>
    private readonly object synchronization = new();

    /// <summary>
    /// 标记当前异步流程正在写日志，防止 EF Core 的命令日志再次进入写入器形成递归。
    /// </summary>
    private static readonly AsyncLocal<bool> Writing = new();

    /// <summary>
    /// 获取当前异步流程是否正在写日志，供批量包装器在事件入口处拦截递归事件。
    /// </summary>
    internal static bool IsWriting => Writing.Value;

    /// <summary>
    /// 同步持久化单条日志；写入失败只输出到 Serilog SelfLog，不能影响业务流程。
    /// </summary>
    /// <param name="logEvent">Serilog 生成的完整日志事件。</param>
    public void Emit(LogEvent logEvent)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        if (Writing.Value)
        {
            return;
        }

        lock (synchronization)
        {
            if (Writing.Value)
            {
                return;
            }

            Writing.Value = true;
            try
            {
                using var database = new ApplicationLogDbContext(options);
                database.Events.Add(CreateEntry(logEvent));
                database.SaveChanges();
            }
            catch (Exception exception)
            {
                SelfLog.WriteLine("应用日志写入失败：{0}", exception);
            }
            finally
            {
                Writing.Value = false;
            }
        }
    }

    /// <summary>
    /// 把一批日志事件在一个事务中写入应用日志存储；单条事件转换失败时只跳过该条，不影响整批落库。
    /// </summary>
    /// <param name="batch">等待写入的日志事件批次。</param>
    /// <returns>批量写入任务。</returns>
    public async Task EmitBatchAsync(IEnumerable<LogEvent> batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        var entries = new List<ApplicationLogEntry>();
        foreach (LogEvent logEvent in batch)
        {
            try
            {
                entries.Add(CreateEntry(logEvent));
            }
            catch (Exception exception)
            {
                SelfLog.WriteLine("应用日志事件转换失败：{0}", exception);
            }
        }

        if (entries.Count == 0)
        {
            return;
        }

        Writing.Value = true;
        try
        {
            using var database = new ApplicationLogDbContext(options);
            database.Events.AddRange(entries);
            await database.SaveChangesAsync();
        }
        catch (Exception exception)
        {
            SelfLog.WriteLine("应用日志批量写入失败：{0}", exception);
        }
        finally
        {
            Writing.Value = false;
        }
    }

    /// <summary>
    /// 批量队列为空时的回调；本写入器无需额外动作。
    /// </summary>
    /// <returns>已完成任务。</returns>
    public Task OnEmptyBatchAsync()
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// 将 Serilog 事件转换为可跨数据库保存的实体。
    /// </summary>
    /// <param name="logEvent">Serilog 生成的完整日志事件。</param>
    /// <returns>待写入日志存储的实体。</returns>
    private static ApplicationLogEntry CreateEntry(LogEvent logEvent)
    {
        string? exceptionJson = logEvent.Exception == null
            ? null
            : ReadStringProperty(logEvent, "ExceptionJson") ?? ExceptionLogSerializer.Serialize(logEvent.Exception);
        string? traceId = logEvent.TraceId == default
            ? ReadStringProperty(logEvent, "TraceId") ?? ReadStringProperty(logEvent, "RequestTraceId")
            : logEvent.TraceId.ToString();
        string? spanId = logEvent.SpanId == default
            ? ReadStringProperty(logEvent, "SpanId")
            : logEvent.SpanId.ToString();

        return new ApplicationLogEntry
        {
            TimestampUtc = logEvent.Timestamp.UtcDateTime,
            Level = logEvent.Level.ToString(),
            MessageTemplate = logEvent.MessageTemplate.Text,
            Message = logEvent.RenderMessage(CultureInfo.InvariantCulture),
            Exception = exceptionJson,
            Properties = RenderProperties(logEvent.Properties),
            TraceId = traceId,
            SpanId = spanId
        };
    }

    /// <summary>
    /// 从结构化属性中读取文本值，供没有 Activity 跟踪标识但仍显式写入 TraceId 的日志使用。
    /// </summary>
    /// <param name="logEvent">当前日志事件。</param>
    /// <param name="propertyName">待读取的属性名称。</param>
    /// <returns>属性中的字符串值；不存在或类型不匹配时为空。</returns>
    private static string? ReadStringProperty(LogEvent logEvent, string propertyName)
    {
        if (!logEvent.Properties.TryGetValue(propertyName, out LogEventPropertyValue? value))
        {
            return null;
        }

        return value is ScalarValue { Value: string text } && !string.IsNullOrWhiteSpace(text) ? text : null;
    }

    /// <summary>
    /// 把 Serilog 属性字典序列化为保持类型和值层级的 JSON 对象，并略去已单独存储的异常 JSON。
    /// </summary>
    /// <param name="properties">当前事件的结构化属性。</param>
    /// <returns>可由标准 JSON 解析器读取的属性对象文本。</returns>
    private static string RenderProperties(IReadOnlyDictionary<string, LogEventPropertyValue> properties)
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        writer.Write('{');
        bool first = true;
        foreach ((string name, LogEventPropertyValue value) in properties)
        {
            if (name == "ExceptionJson")
            {
                continue;
            }

            if (!first)
            {
                writer.Write(',');
            }

            first = false;
            writer.Write(JsonSerializer.Serialize(name));
            writer.Write(':');
            JsonValueFormatter.Format(value, writer);
        }

        writer.Write('}');
        return writer.ToString();
    }
}
