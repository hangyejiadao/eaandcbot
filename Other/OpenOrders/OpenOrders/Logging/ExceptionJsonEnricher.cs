using OpenOrders.Application.Common;
using Serilog.Core;
using Serilog.Events;

namespace OpenOrders.Logging;

/// <summary>为所有带异常的 Serilog 事件补充统一 JSON 属性，供文本输出和结构化日志接收器共用。</summary>
public sealed class ExceptionJsonEnricher : ILogEventEnricher
{
    /// <summary>把当前事件的异常链序列化为 <c>ExceptionJson</c> 标量属性；无异常时不添加属性。</summary>
    /// <param name="logEvent">即将写往各个接收器的 Serilog 事件。</param>
    /// <param name="propertyFactory">Serilog 提供的日志属性工厂。</param>
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        if (logEvent.Exception == null)
        {
            return;
        }
        string exceptionJson = ExceptionLogSerializer.Serialize(logEvent.Exception);
        LogEventProperty property = propertyFactory.CreateProperty("ExceptionJson", exceptionJson);
        logEvent.AddPropertyIfAbsent(property);
    }
}