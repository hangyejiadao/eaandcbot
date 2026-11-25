using Microsoft.EntityFrameworkCore;
using OpenOrders.Infrastructure.Persistence;
using Serilog.Core;
using Serilog.Events;
using Serilog.Sinks.PeriodicBatching;

namespace OpenOrders.Logging;

/// <summary>
/// 把应用日志事件先送入 Serilog 批量队列，再由 <see cref="EfCoreApplicationLogSink"/> 成批写入数据库，
/// 避免逐条日志一个事务造成 SQLite 预写日志频繁刷盘；写库期间本流程产生的 EF 命令日志会在入口被拦截，防止递归入队。
/// </summary>
public sealed class BatchingApplicationLogSink : ILogEventSink, IDisposable
{
    /// <summary>
    /// 每批最多写入的日志条数。
    /// </summary>
    private const int BatchSizeLimit = 200;

    /// <summary>
    /// 队列最多积压的日志条数，超出后新事件被丢弃，防止日志积压耗尽内存。
    /// </summary>
    private const int QueueLimit = 10000;

    /// <summary>
    /// 负责排队和定时成批回调的 Serilog 批量写入器。
    /// </summary>
    private readonly PeriodicBatchingSink batchingSink;

    /// <summary>
    /// 创建批量写入器：每 2 秒或攒满一批时，把队列中的日志一次性交给 EF Core 写入器落库。
    /// </summary>
    /// <param name="options">用于创建日志数据库上下文的 EF Core 选项。</param>
    public BatchingApplicationLogSink(DbContextOptions<ApplicationLogDbContext> options)
    {
        var batchedSink = new EfCoreApplicationLogSink(options);
        var batchingOptions = new PeriodicBatchingSinkOptions
        {
            BatchSizeLimit = BatchSizeLimit,
            Period = TimeSpan.FromSeconds(2),
            QueueLimit = QueueLimit
        };
        batchingSink = new PeriodicBatchingSink(batchedSink, batchingOptions);
    }

    /// <summary>
    /// 把单条日志事件送入批量队列；当前流程正在写库时产生的事件直接丢弃，避免 EF 命令日志递归入队。
    /// </summary>
    /// <param name="logEvent">Serilog 生成的日志事件。</param>
    public void Emit(LogEvent logEvent)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        if (EfCoreApplicationLogSink.IsWriting)
        {
            return;
        }

        batchingSink.Emit(logEvent);
    }

    /// <summary>
    /// 释放批量写入器，释放前会把队列中剩余的日志尽量写完。
    /// </summary>
    public void Dispose()
    {
        batchingSink.Dispose();
    }
}
