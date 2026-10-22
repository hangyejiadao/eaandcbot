using System;
using System.Collections.Generic;
using SupportResistance.Core;

namespace SupportResistance.Service;

/// <summary>
/// 表示 Docker 分析服务的 HTTP 请求。
/// </summary>
public sealed class AnalyzeHttpRequest
{
    /// <summary>获取或设置品种名称。</summary>
    public string Symbol { get; set; } = string.Empty;

    /// <summary>获取或设置决策截止 UTC 时间。</summary>
    public DateTime CutoffUtc { get; set; }

    /// <summary>获取或设置 H1 已收盘 K 线。</summary>
    public List<PriceBar> H1Bars { get; set; } = new();

    /// <summary>获取或设置进场周期已收盘 K 线。</summary>
    public List<PriceBar> EntryBars { get; set; } = new();

    /// <summary>获取或设置当前 Bid。</summary>
    public double Bid { get; set; }

    /// <summary>获取或设置当前 Ask。</summary>
    public double Ask { get; set; }

    /// <summary>获取或设置最近报价 UTC 时间。</summary>
    public DateTime QuoteTimeUtc { get; set; }

    /// <summary>获取或设置 H1 周期分钟数。</summary>
    public int SrTimeframeMinutes { get; set; } = 60;

    /// <summary>获取或设置进场周期分钟数。</summary>
    public int EntryTimeframeMinutes { get; set; } = 15;

    /// <summary>获取或设置已消耗区域 ID。</summary>
    public List<string> ConsumedZoneIds { get; set; } = new();

    /// <summary>获取或设置分析参数。</summary>
    public AnalysisParameters Parameters { get; set; } = new();

    /// <summary>获取或设置线性估值输入。</summary>
    public InstrumentOptions Instrument { get; set; } = new();
}

/// <summary>
/// 表示离线线性估值参数。
/// </summary>
public sealed class InstrumentOptions
{
    /// <summary>获取或设置最小价格步长。</summary>
    public double TickSize { get; set; } = 0.01;

    /// <summary>获取或设置一个 pip 的价格距离。</summary>
    public double PipSize { get; set; } = 0.01;

    /// <summary>获取或设置最小下单 units。</summary>
    public double VolumeInUnitsMin { get; set; } = 1;

    /// <summary>获取或设置最大下单 units。</summary>
    public double VolumeInUnitsMax { get; set; } = 100000;

    /// <summary>获取或设置下单 units 步长。</summary>
    public double VolumeInUnitsStep { get; set; } = 1;

    /// <summary>获取或设置每个显示 lot 对应的 units。</summary>
    public double VolumeInUnitsPerLot { get; set; } = 100;

    /// <summary>获取或设置每手每 1.0 价格变动对应的账户货币金额。</summary>
    public double AccountValuePerPriceUnitPerLot { get; set; } = 100;

    /// <summary>获取或设置每手往返佣金。</summary>
    public double CommissionPerLot { get; set; } = -1;

    /// <summary>获取或设置每手隔夜费预留。</summary>
    public double SwapPerLot { get; set; }

    /// <summary>获取或设置账户余额。</summary>
    public double AccountBalance { get; set; }

    /// <summary>获取或设置账户权益。</summary>
    public double AccountEquity { get; set; }

    /// <summary>获取或设置可用保证金。</summary>
    public double FreeMargin { get; set; }

    /// <summary>获取或设置每 unit 预估保证金。</summary>
    public double EstimatedMarginPerUnit { get; set; }
}

/// <summary>
/// 表示服务健康状态。
/// </summary>
public sealed class HealthResponse
{
    /// <summary>获取或设置服务状态。</summary>
    public string Status { get; set; } = "ok";

    /// <summary>获取或设置服务版本。</summary>
    public string Version { get; set; } = "1.0.0";

    /// <summary>获取或设置 UTC 响应时间。</summary>
    public DateTime UtcTime { get; set; }
}

/// <summary>
/// 表示服务能力说明。
/// </summary>
public sealed class ServiceInfoResponse
{
    /// <summary>获取或设置服务名称。</summary>
    public string Service { get; set; } = "SupportResistance.Service";

    /// <summary>获取或设置支持的接口。</summary>
    public IReadOnlyList<string> Endpoints { get; set; } = Array.Empty<string>();

    /// <summary>获取或设置部署边界说明。</summary>
    public string DeploymentNote { get; set; } = string.Empty;
}
