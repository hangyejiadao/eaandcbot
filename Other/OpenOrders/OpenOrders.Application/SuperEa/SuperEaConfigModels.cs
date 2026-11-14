namespace OpenOrders.Application.SuperEa;

/// <summary>MT5 图表周期枚举，数值与 MT5 的 ENUM_TIMEFRAMES 完全一致，保证配置文件可被 SuperEa.dll 原样读写。</summary>
public enum MtTimeframes
{
    /// <summary>当前图表周期。</summary>
    PERIOD_CURRENT = 0,

    /// <summary>1 分钟周期。</summary>
    PERIOD_M1 = 1,

    /// <summary>2 分钟周期。</summary>
    PERIOD_M2 = 2,

    /// <summary>3 分钟周期。</summary>
    PERIOD_M3 = 3,

    /// <summary>4 分钟周期。</summary>
    PERIOD_M4 = 4,

    /// <summary>5 分钟周期。</summary>
    PERIOD_M5 = 5,

    /// <summary>6 分钟周期。</summary>
    PERIOD_M6 = 6,

    /// <summary>10 分钟周期。</summary>
    PERIOD_M10 = 10,

    /// <summary>12 分钟周期。</summary>
    PERIOD_M12 = 12,

    /// <summary>15 分钟周期。</summary>
    PERIOD_M15 = 15,

    /// <summary>20 分钟周期。</summary>
    PERIOD_M20 = 20,

    /// <summary>30 分钟周期。</summary>
    PERIOD_M30 = 30,

    /// <summary>1 小时周期。</summary>
    PERIOD_H1 = 16385,

    /// <summary>2 小时周期。</summary>
    PERIOD_H2 = 16386,

    /// <summary>3 小时周期。</summary>
    PERIOD_H3 = 16387,

    /// <summary>4 小时周期。</summary>
    PERIOD_H4 = 16388,

    /// <summary>6 小时周期。</summary>
    PERIOD_H6 = 16390,

    /// <summary>8 小时周期。</summary>
    PERIOD_H8 = 16392,

    /// <summary>12 小时周期。</summary>
    PERIOD_H12 = 16396,

    /// <summary>日线周期。</summary>
    PERIOD_D1 = 16408,

    /// <summary>周线周期。</summary>
    PERIOD_W1 = 32769,

    /// <summary>月线周期。</summary>
    PERIOD_MN1 = 49153
}

/// <summary>MT5 应用价格枚举，数值与 MT5 的 ENUM_APPLIED_PRICE 完全一致。</summary>
public enum MtAppliedPrice
{
    /// <summary>收盘价。</summary>
    PRICE_CLOSE = 1,

    /// <summary>开盘价。</summary>
    PRICE_OPEN = 2,

    /// <summary>最高价。</summary>
    PRICE_HIGH = 3,

    /// <summary>最低价。</summary>
    PRICE_LOW = 4,

    /// <summary>中间价，(high + low)/2。</summary>
    PRICE_MEDIAN = 5,

    /// <summary>典型价，(high + low + close)/3。</summary>
    PRICE_TYPICAL = 6,

    /// <summary>加权价，(high + low + close + close)/4。</summary>
    PRICE_WEIGHTED = 7
}

/// <summary>MT5 均线平滑方法枚举，数值与 MT5 的 ENUM_MA_METHOD 完全一致。</summary>
public enum MtMaMethod
{
    /// <summary>简单平均。</summary>
    MODE_SMA = 0,

    /// <summary>指数平均。</summary>
    MODE_EMA = 1,

    /// <summary>平滑平均。</summary>
    MODE_SMMA = 2,

    /// <summary>线性加权平均。</summary>
    MODE_LWMA = 3
}

/// <summary>策略开仓方向，数值与 SuperEa 的 OrderTypeEnum 一致。</summary>
public enum SuperEaOrderType
{
    /// <summary>做多。</summary>
    Buy = 1,

    /// <summary>做空。</summary>
    Sell = 2
}

/// <summary>策略交易频率，数值与 SuperEa 的 TradeFrequencyEnum 一致。</summary>
public enum SuperEaTradeFrequency
{
    /// <summary>一次性：触发后只执行一次。</summary>
    Once = 0,

    /// <summary>循环：可重复触发。</summary>
    Circulation = 1
}

/// <summary>SuperEa 一份完整的策略配置：对应 {品种}Config.json 的内容，也是 EA 启动时经 SetInitJson 读入的 StrategySummary。</summary>
public sealed class StrategySummary
{
    /// <summary>策略列表。</summary>
    public IList<Strategy> Strategies { get; set; } = new List<Strategy>();

    /// <summary>全局仓位设置。</summary>
    public PositionSetEntity PositionSet { get; set; } = new PositionSetEntity();

    /// <summary>全局止损点数，默认 800 点。</summary>
    public int StopLossPoint { get; set; } = 800;

    /// <summary>全局止盈点数，默认 1500 点。</summary>
    public int ProfitPoint { get; set; } = 1500;

    /// <summary>全局逆势加仓设置。</summary>
    public AddPositionAgainstTrendModel AddPositionAgainstTrend { get; set; } = new AddPositionAgainstTrendModel();
}

/// <summary>SuperEa 的一条策略：开关、方向、平仓开关、仓位与逆势加仓，以及 RSI、均线、MACD、画线五组开仓条件。</summary>
public sealed class Strategy
{
    /// <summary>初始化一条策略，复刻 WinForm 版 Strategy 的默认条件组（每组两条、均未启用）。</summary>
    public Strategy()
    {
        Init();
    }

    /// <summary>是否启用该策略。</summary>
    public bool IsActive { get; set; }

    /// <summary>是否关闭反向订单，默认开启。</summary>
    public bool CloseReverseOrder { get; set; } = true;

    /// <summary>开仓方向，默认做多。</summary>
    public SuperEaOrderType OrderType { get; set; } = SuperEaOrderType.Buy;

    /// <summary>策略编号（雪花编号），与 EA 侧保存的编号保持一致。</summary>
    public long Id { get; set; }

    /// <summary>策略名称，可为空。</summary>
    public string? StrategyName { get; set; }

    /// <summary>本策略的仓位设置。</summary>
    public PositionSetEntity PositionSet { get; set; } = new PositionSetEntity();

    /// <summary>是否平多单，默认开启。</summary>
    public bool IsCloseBuy { get; set; } = true;

    /// <summary>是否平空单，默认开启。</summary>
    public bool IsCloseSell { get; set; } = true;

    /// <summary>本策略的逆势加仓设置。</summary>
    public AddPositionAgainstTrendModel PositionAgainstTrend { get; set; } = new AddPositionAgainstTrendModel();

    /// <summary>RSI 突破开仓条件，固定两条。</summary>
    public RsiBreakEntity[] RsiBreakEntity { get; set; } = new RsiBreakEntity[]
    {
        new RsiBreakEntity
        {
            IsActive = false
        },
        new RsiBreakEntity
        {
            IsActive = false
        }
    };

    /// <summary>均线排列开仓条件列表。</summary>
    public IList<MaArrangeEntity> MaArrangeEntity { get; set; } = new List<MaArrangeEntity>();

    /// <summary>均线交叉开仓条件列表。</summary>
    public IList<MaCrossEntity> MaCrossEntity { get; set; } = new List<MaCrossEntity>();

    /// <summary>MACD 交叉开仓条件列表（类名沿用 DLL 中的原始拼写 MacdCrossEnttiy 对应的条件类型）。</summary>
    public IList<MacdCrossEnttiy> MacdCrossEntities { get; set; } = new List<MacdCrossEnttiy>();

    /// <summary>MACD 零轴开仓条件列表。</summary>
    public IList<MacdZeroEntity> MacdZeroEntities { get; set; } = new List<MacdZeroEntity>();

    /// <summary>交易频率，默认一次性。</summary>
    public SuperEaTradeFrequency TradeFrequency { get; set; } = SuperEaTradeFrequency.Once;

    /// <summary>策略创建时间（本地时间，与 DLL 序列化口径一致）。</summary>
    public DateTime CreateTime { get; set; } = DateTime.Now;

    /// <summary>创建时间的展示文本，由 CreateTime 格式化得到；反序列化时忽略。</summary>
    public string CreateTimeDes => CreateTime.ToString("yyyy-MM-dd HH:mm:ss");

    /// <summary>画线突破开仓条件（八个方向的画线名称）。</summary>
    public LineEntity LineEntity { get; set; } = new LineEntity();

    /// <summary>复刻 WinForm 版 Strategy.Init：启用策略并预置每组两条未启用条件。</summary>
    public void Init()
    {
        IsActive = true;
        RsiBreakEntity = new RsiBreakEntity[]
        {
            new RsiBreakEntity(),
            new RsiBreakEntity()
        };
        IsCloseBuy = true;
        IsCloseSell = true;
        MaArrangeEntity = new List<MaArrangeEntity>
        {
            new MaArrangeEntity(),
            new MaArrangeEntity()
        };
        MaCrossEntity = new List<MaCrossEntity>
        {
            new MaCrossEntity(),
            new MaCrossEntity()
        };
        MacdZeroEntities = new List<MacdZeroEntity>
        {
            new MacdZeroEntity(),
            new MacdZeroEntity()
        };
        MacdCrossEntities = new List<MacdCrossEnttiy>
        {
            new MacdCrossEnttiy(),
            new MacdCrossEnttiy()
        };
    }
}

/// <summary>仓位设置：固定手数或按余额百分比，二选一。</summary>
public sealed class PositionSetEntity
{
    /// <summary>是否固定仓位。</summary>
    public bool IsFixedPosition { get; set; }

    /// <summary>是否百分比仓位，默认是。</summary>
    public bool IsPercentage { get; set; } = true;

    /// <summary>固定仓位值（手）。</summary>
    public double FixedPositionValue { get; set; }

    /// <summary>百分比仓位值，默认 10，WinForm 版限制不超过 10。</summary>
    public int PercentageValue { get; set; } = 10;
}

/// <summary>逆势加仓设置：达到起始点数后，按间隔逐层加仓，最多加指定层数。</summary>
public sealed class AddPositionAgainstTrendModel
{
    /// <summary>加仓间隔（点），默认 600 点。</summary>
    public int AddPositionInterval { get; set; } = 600;

    /// <summary>最大加仓层数，默认 1 层。</summary>
    public int MaxAddPositionCount { get; set; } = 1;

    /// <summary>开始加仓的逆势点数，默认 800 点。</summary>
    public int StartPoint { get; set; } = 800;

    /// <summary>是否启用逆势加仓，默认不启用。</summary>
    public bool IsActive { get; set; } = false;
}

/// <summary>RSI 条件基类：周期、时间周期与应用价格。</summary>
public class RsiBaseEntity
{
    /// <summary>RSI 平均周期，默认 14。</summary>
    public int Period { get; set; } = 14;

    /// <summary>时间周期，默认 H1。</summary>
    public MtTimeframes Time { get; set; } = MtTimeframes.PERIOD_H1;

    /// <summary>应用价格，默认收盘价；属性名沿用 DLL 的 Applied_Price。</summary>
    public MtAppliedPrice Applied_Price { get; set; } = MtAppliedPrice.PRICE_CLOSE;
}

/// <summary>RSI 突破开仓条件：RSI 突破买入值或卖出值时触发。</summary>
public sealed class RsiBreakEntity : RsiBaseEntity
{
    /// <summary>是否启用该条件。</summary>
    public bool IsActive { get; set; }

    /// <summary>突破买入的 RSI 值。</summary>
    public int BreakBuyValue { get; set; }

    /// <summary>突破卖出的 RSI 值。</summary>
    public int BreakSellValue { get; set; }
}

/// <summary>RSI 超买超卖条件（DLL 模型中保留，当前策略未直接引用）。</summary>
public sealed class RsiOverBuyOverSellEntity : RsiBaseEntity
{
    /// <summary>是否启用超买超卖判断。</summary>
    public bool IsOverBuyOverSell { get; set; }

    /// <summary>超卖值。</summary>
    public int OverSellValue { get; set; }

    /// <summary>超买值。</summary>
    public int OverBuyValue { get; set; }
}

/// <summary>均线排列开仓条件：短、中、长三条均线的排列。</summary>
public sealed class MaArrangeEntity
{
    /// <summary>是否启用该条件，默认不启用。</summary>
    public bool IsActive { get; set; } = false;

    /// <summary>短均线周期。</summary>
    public int ShortMaPeriod { get; set; }

    /// <summary>中均线周期。</summary>
    public int MiddleMaPeriod { get; set; }

    /// <summary>长均线周期。</summary>
    public int LongMaPeriod { get; set; }

    /// <summary>均线平移。</summary>
    public int MaShift { get; set; }

    /// <summary>时间周期，默认当前周期。</summary>
    public MtTimeframes Time { get; set; }

    /// <summary>均线平滑方法，默认简单平均。</summary>
    public MtMaMethod MaMethod { get; set; }

    /// <summary>应用价格，默认收盘价。</summary>
    public MtAppliedPrice AppliedPrice { get; set; } = MtAppliedPrice.PRICE_CLOSE;
}

/// <summary>均线交叉开仓条件：短、长两条均线的交叉。</summary>
public sealed class MaCrossEntity
{
    /// <summary>是否启用该条件，默认不启用。</summary>
    public bool IsActive { get; set; } = false;

    /// <summary>短均线周期。</summary>
    public int ShortMaPeriod { get; set; }

    /// <summary>长均线周期。</summary>
    public int LongMaPeriod { get; set; }

    /// <summary>均线平移。</summary>
    public int MaShift { get; set; }

    /// <summary>时间周期，默认当前周期。</summary>
    public MtTimeframes Time { get; set; }

    /// <summary>均线平滑方法，默认简单平均。</summary>
    public MtMaMethod MaMethod { get; set; }

    /// <summary>应用价格，默认收盘价。</summary>
    public MtAppliedPrice AppliedPrice { get; set; } = MtAppliedPrice.PRICE_CLOSE;
}

/// <summary>MACD 条件基类：快慢 EMA 周期、信号周期、应用价格与时间周期；属性名沿用 DLL 的原始命名。</summary>
public class MacdBaseEntity
{
    /// <summary>快线 EMA 周期，默认 12。</summary>
    public int Fast_EMA_PERIOD { get; set; } = 12;

    /// <summary>慢线 EMA 周期，默认 26。</summary>
    public int SLOW_EMA_PERIOD { get; set; } = 26;

    /// <summary>信号线 SMA 周期，默认 9。</summary>
    public int MACD_SMA { get; set; } = 9;

    /// <summary>应用价格，默认收盘价；属性名沿用 DLL 的 Applied_Price。</summary>
    public MtAppliedPrice Applied_Price { get; set; } = MtAppliedPrice.PRICE_CLOSE;

    /// <summary>时间周期，默认 H1。</summary>
    public MtTimeframes Time { get; set; } = MtTimeframes.PERIOD_H1;
}

/// <summary>MACD 零轴开仓条件。</summary>
public sealed class MacdZeroEntity : MacdBaseEntity
{
    /// <summary>是否启用该条件。</summary>
    public bool IsActive { get; set; }
}

/// <summary>MACD 交叉开仓条件；类名沿用 DLL 中的原始拼写 MacdCrossEnttiy，保证与既有代码和文档对照一致。</summary>
public sealed class MacdCrossEnttiy : MacdBaseEntity
{
    /// <summary>是否启用该条件。</summary>
    public bool IsActive { get; set; }
}

/// <summary>画线突破开仓条件：八个方向的画线名称，EA 侧按名称匹配图表画线。</summary>
public sealed class LineEntity
{
    /// <summary>上实破多单的画线名称。</summary>
    public string? UpBreakBuy { get; set; }

    /// <summary>下实破空单的画线名称。</summary>
    public string? DownBreakSell { get; set; }

    /// <summary>上虚破空单的画线名称。</summary>
    public string? UpVirtualBreakSell { get; set; }

    /// <summary>下虚破多单的画线名称。</summary>
    public string? DownVirtualBreakBuy { get; set; }

    /// <summary>上实破趋势线多单的画线名称（属性名沿用 DLL 的 UpRealBeakTrendLineBuy 拼写）。</summary>
    public string? UpRealBeakTrendLineBuy { get; set; }

    /// <summary>下实破趋势线空单的画线名称。</summary>
    public string? DownRealBreakTrendLineSell { get; set; }

    /// <summary>上虚破趋势线空单的画线名称。</summary>
    public string? UpVirtualBreakTrendLineSell { get; set; }

    /// <summary>下虚破趋势线多单的画线名称。</summary>
    public string? DownVirtualBreakTrendLineBuy { get; set; }
}
