using System;

namespace MacdRsiCrossBot.Core
{
    /// <summary>
    /// 指标计算价格口径，对应 MQL5 的 ENUM_APPLIED_PRICE。
    /// </summary>
    public enum AppliedPriceMode
    {
        /// <summary>收盘价（Close）。</summary>
        Close = 0,

        /// <summary>开盘价（Open）。</summary>
        Open = 1,

        /// <summary>最高价（High）。</summary>
        High = 2,

        /// <summary>最低价（Low）。</summary>
        Low = 3,

        /// <summary>中位价（(High + Low) / 2）。</summary>
        Median = 4,

        /// <summary>典型价（(High + Low + Close) / 3）。</summary>
        Typical = 5,

        /// <summary>加权收盘价（(High + Low + 2 * Close) / 4）。</summary>
        Weighted = 6
    }

    /// <summary>
    /// 已收盘 K 线的 RSI 所在区域。
    /// </summary>
    public enum RsiZone
    {
        /// <summary>尚未完成有效评估。</summary>
        Unknown = 0,

        /// <summary>超卖区（RSI &lt;= OversoldLevel）。</summary>
        Oversold = 1,

        /// <summary>中性区（介于超卖与超买阈值之间）。</summary>
        Neutral = 2,

        /// <summary>超买区（RSI &gt;= OverboughtLevel）。</summary>
        Overbought = 3
    }

    /// <summary>
    /// 当前由 RSI 触发、正在等待后续 MACD 交叉确认的方向状态。
    /// </summary>
    public enum PendingSignalDirection
    {
        /// <summary>当前无等待确认的信号。</summary>
        None = 0,

        /// <summary>RSI 已进入超卖区，等待后续 MACD 金叉做多。</summary>
        Long = 1,

        /// <summary>RSI 已进入超买区，等待后续 MACD 死叉做空。</summary>
        Short = 2
    }

    /// <summary>
    /// 策略引擎评估后输出的入场动作类型。
    /// </summary>
    public enum EntrySignalType
    {
        /// <summary>本轮无入场信号。</summary>
        None = 0,

        /// <summary>满足“RSI 超卖在前 + 后续 MACD 金叉”做多条件。</summary>
        Buy = 1,

        /// <summary>满足“RSI 超买在前 + 后续 MACD 死叉”做空条件。</summary>
        Sell = 2
    }

    /// <summary>
    /// 已收盘 MACD K 线上观测到的交叉方向。
    /// </summary>
    public enum MacdCrossDirection
    {
        /// <summary>本根已收盘 MACD 未发生金叉或死叉。</summary>
        None = 0,

        /// <summary>MACD 主线上穿信号线（金叉）。</summary>
        GoldenCross = 1,

        /// <summary>MACD 主线下穿信号线（死叉）。</summary>
        DeathCross = 2
    }

    /// <summary>
    /// 已收盘 MACD K 线的主线与信号线相对状态（区分新交叉与交叉延续）。
    /// </summary>
    public enum MacdRelationState
    {
        /// <summary>尚未计算或数据不可用。</summary>
        Unknown = 0,

        /// <summary>本根已收盘柱新形成金叉（主线上穿信号线）。</summary>
        GoldenCross = 1,

        /// <summary>本根已收盘柱新形成死叉（主线下穿信号线）。</summary>
        DeathCross = 2,

        /// <summary>金叉延续状态（主线持续高于信号线，未新交叉）。</summary>
        BullishContinuation = 3,

        /// <summary>死叉延续状态（主线持续低于信号线，未新交叉）。</summary>
        BearishContinuation = 4,

        /// <summary>粘合状态（主线等于信号线）。</summary>
        Neutral = 5
    }

    /// <summary>
    /// 已收盘 MACD 发生金叉/死叉但未触发入场信号的具体原因。
    /// </summary>
    public enum MacdCrossSkipReason
    {
        /// <summary>无跳过原因（未发生交叉，或已正常触发开仓信号）。</summary>
        None = 0,

        /// <summary>当前没有等待中的 RSI 超卖/超买状态。</summary>
        NoPendingSignal = 1,

        /// <summary>当前等待方向与 MACD 交叉方向相反。</summary>
        PendingDirectionMismatch = 2,

        /// <summary>RSI 登记生效的收盘时间不早于本根 MACD K 线的收盘时间。</summary>
        ArmedNotBeforeMacdBar = 3,

        /// <summary>交叉触发时最新已收盘 RSI 已反转至对侧极值区。</summary>
        OppositeRsiZone = 4
    }

    /// <summary>
    /// RSI + 跨周期 MACD 交叉策略的核心配置快照，在运行前需调用 <see cref="Validate"/>。
    /// </summary>
    public sealed class MacdRsiCrossSettings
    {
        /// <summary>RSI 计算周期（单位：根 K 线）。</summary>
        public int RsiPeriod { get; init; } = 14;

        /// <summary>RSI 超卖阈值（0 &lt; OversoldLevel &lt; OverboughtLevel &lt; 100）。</summary>
        public double OversoldLevel { get; init; } = 30.0;

        /// <summary>RSI 超买阈值（0 &lt; OversoldLevel &lt; OverboughtLevel &lt; 100）。</summary>
        public double OverboughtLevel { get; init; } = 70.0;

        /// <summary>MACD 快线周期（单位：根 K 线，须小于慢线周期）。</summary>
        public int MacdFastPeriod { get; init; } = 12;

        /// <summary>MACD 慢线周期（单位：根 K 线）。</summary>
        public int MacdSlowPeriod { get; init; } = 26;

        /// <summary>MACD 信号线周期（单位：根 K 线）。</summary>
        public int MacdSignalPeriod { get; init; } = 9;

        /// <summary>每次交易手数（单位：手，须大于 0）。</summary>
        public double LotSize { get; init; } = 0.10;

        /// <summary>本策略在当前品种上的最大同时持仓笔数（单位：笔，须大于等于 1）。</summary>
        public int MaxPositions { get; init; } = 1;

        /// <summary>是否允许发送实际交易请求。</summary>
        public bool EnableTrading { get; init; } = true;

        /// <summary>是否启用 ATR 止损。</summary>
        public bool UseAtrStopLoss { get; init; } = true;

        /// <summary>ATR 止损距离倍数（须大于 0）。</summary>
        public double AtrStopMultiplier { get; init; } = 1.5;

        /// <summary>是否启用 ATR 止盈。</summary>
        public bool UseAtrTakeProfit { get; init; } = true;

        /// <summary>ATR 止盈距离倍数（须大于 0）。</summary>
        public double AtrTakeProfitMultiplier { get; init; } = 3.0;

        /// <summary>ATR 计算周期（单位：根 K 线，启用 ATR 保护时须大于 0）。</summary>
        public int AtrPeriod { get; init; } = 14;

        /// <summary>是否启用分档移动止损。</summary>
        public bool UseTrailingStop { get; init; }

        /// <summary>第一档触发金额（单位：每手账户货币）。</summary>
        public double TrailTrigger1 { get; init; } = 100.0;

        /// <summary>第一档锁利金额（单位：每手账户货币）。</summary>
        public double TrailLock1 { get; init; } = 10.0;

        /// <summary>第二档触发金额（单位：每手账户货币）。</summary>
        public double TrailTrigger2 { get; init; } = 150.0;

        /// <summary>第二档锁利金额（单位：每手账户货币）。</summary>
        public double TrailLock2 { get; init; } = 50.0;

        /// <summary>第三档触发金额（单位：每手账户货币）。</summary>
        public double TrailTrigger3 { get; init; } = 200.0;

        /// <summary>第三档锁利金额（单位：每手账户货币）。</summary>
        public double TrailLock3 { get; init; } = 60.0;

        /// <summary>策略持仓识别标签（不能为空）。</summary>
        public string Label { get; init; } = "EAHubs.MacdRsiCrossBot.v1";

        /// <summary>
        /// 校验全部策略与风控参数是否在合法边界内。
        /// </summary>
        /// <param name="errorMessage">校验失败时输出具体中文错误原因；成功时为空字符串。</param>
        /// <returns>全部参数合法时返回 true，否则返回 false。</returns>
        public bool Validate(out string errorMessage)
        {
            if (RsiPeriod <= 0)
            {
                errorMessage = "参数错误：RSI 周期必须大于 0。";
                return false;
            }

            if (OversoldLevel <= 0.0 || OverboughtLevel >= 100.0 || OversoldLevel >= OverboughtLevel)
            {
                errorMessage = "参数错误：RSI 阈值必须满足 0 < 超卖阈值 < 超买阈值 < 100。";
                return false;
            }

            if (MacdFastPeriod <= 0 || MacdSlowPeriod <= 0 || MacdSignalPeriod <= 0 || MacdFastPeriod >= MacdSlowPeriod)
            {
                errorMessage = "参数错误：MACD 周期必须满足 0 < 快线周期 < 慢线周期，且信号线周期 > 0。";
                return false;
            }

            if (LotSize <= 0.0 || double.IsNaN(LotSize) || double.IsInfinity(LotSize))
            {
                errorMessage = "参数错误：每次交易手数必须大于 0。";
                return false;
            }

            if (MaxPositions < 1)
            {
                errorMessage = "参数错误：最大同时持仓数必须大于等于 1。";
                return false;
            }

            if (string.IsNullOrWhiteSpace(Label))
            {
                errorMessage = "参数错误：策略持仓标签不能为空。";
                return false;
            }

            if (EnableTrading && !UseAtrStopLoss)
            {
                errorMessage = "风控拦截：启用实际下单时必须开启 ATR 止损，禁止无止损裸单。";
                return false;
            }

            if ((UseAtrStopLoss || UseAtrTakeProfit) && AtrPeriod <= 0)
            {
                errorMessage = "参数错误：启用 ATR 止盈或止损时，ATR 周期必须大于 0。";
                return false;
            }

            if (UseAtrStopLoss && (AtrStopMultiplier <= 0.0 || double.IsNaN(AtrStopMultiplier) || double.IsInfinity(AtrStopMultiplier)))
            {
                errorMessage = "参数错误：ATR 止损倍数必须大于 0。";
                return false;
            }

            if (UseAtrTakeProfit && (AtrTakeProfitMultiplier <= 0.0 || double.IsNaN(AtrTakeProfitMultiplier) || double.IsInfinity(AtrTakeProfitMultiplier)))
            {
                errorMessage = "参数错误：ATR 止盈倍数必须大于 0。";
                return false;
            }

            if (UseTrailingStop)
            {
                if (TrailTrigger1 <= 0.0 || TrailTrigger2 <= TrailTrigger1 || TrailTrigger3 <= TrailTrigger2)
                {
                    errorMessage = "移动止损参数错误：三档触发金额必须严格递增且均大于 0。";
                    return false;
                }

                if (TrailLock1 < 0.0 || TrailLock2 < TrailLock1 || TrailLock3 < TrailLock2)
                {
                    errorMessage = "移动止损参数错误：三档锁利金额不能为负，且必须逐档递增。";
                    return false;
                }

                if (TrailLock1 >= TrailTrigger1 || TrailLock2 >= TrailTrigger2 || TrailLock3 >= TrailTrigger3)
                {
                    errorMessage = "移动止损参数错误：每档锁利金额必须小于对应档位触发金额。";
                    return false;
                }
            }

            errorMessage = string.Empty;
            return true;
        }
    }

    /// <summary>
    /// 图表周期最新已收盘 K 线的 RSI 数据快照。
    /// </summary>
    public readonly struct ClosedRsiBarSnapshot
    {
        /// <summary>
        /// 初始化已收盘 RSI 快照。
        /// </summary>
        /// <param name="isAvailable">数据是否完整有效。</param>
        /// <param name="barOpenTimeUtc">已收盘图表 K 线的开盘 UTC 时间。</param>
        /// <param name="barCloseTimeUtc">已收盘图表 K 线的收盘 UTC 时间。</param>
        /// <param name="rsiValue">已收盘图表 K 线的 RSI 数值。</param>
        public ClosedRsiBarSnapshot(bool isAvailable, DateTime barOpenTimeUtc, DateTime barCloseTimeUtc, double rsiValue)
        {
            IsAvailable = isAvailable;
            BarOpenTimeUtc = barOpenTimeUtc;
            BarCloseTimeUtc = barCloseTimeUtc;
            RsiValue = rsiValue;
        }

        /// <summary>数据是否完整有效。</summary>
        public bool IsAvailable { get; }

        /// <summary>已收盘图表 K 线的开盘 UTC 时间。</summary>
        public DateTime BarOpenTimeUtc { get; }

        /// <summary>已收盘图表 K 线的收盘 UTC 时间。</summary>
        public DateTime BarCloseTimeUtc { get; }

        /// <summary>已收盘图表 K 线的 RSI 数值。</summary>
        public double RsiValue { get; }

        /// <summary>表示数据未就绪的空快照。</summary>
        public static ClosedRsiBarSnapshot Unavailable => new ClosedRsiBarSnapshot(false, DateTime.MinValue, DateTime.MinValue, double.NaN);
    }

    /// <summary>
    /// MACD 应用周期最近两根已收盘 K 线（shift=1 与 shift=2）的数据快照。
    /// </summary>
    public readonly struct ClosedMacdBarSnapshot
    {
        /// <summary>
        /// 初始化已收盘 MACD 快照。
        /// </summary>
        /// <param name="isAvailable">数据是否完整有效。</param>
        /// <param name="barOpenTimeUtc">最近已收盘 MACD K 线（shift=1）的开盘 UTC 时间。</param>
        /// <param name="barCloseTimeUtc">最近已收盘 MACD K 线（shift=1）的收盘 UTC 时间。</param>
        /// <param name="mainCurrent">最近已收盘 MACD K 线（shift=1）的主线数值。</param>
        /// <param name="mainPrevious">前一根已收盘 MACD K 线（shift=2）的主线数值。</param>
        /// <param name="signalCurrent">最近已收盘 MACD K 线（shift=1）的信号线数值。</param>
        /// <param name="signalPrevious">前一根已收盘 MACD K 线（shift=2）的信号线数值。</param>
        public ClosedMacdBarSnapshot(
            bool isAvailable,
            DateTime barOpenTimeUtc,
            DateTime barCloseTimeUtc,
            double mainCurrent,
            double mainPrevious,
            double signalCurrent,
            double signalPrevious)
        {
            IsAvailable = isAvailable;
            BarOpenTimeUtc = barOpenTimeUtc;
            BarCloseTimeUtc = barCloseTimeUtc;
            MainCurrent = mainCurrent;
            MainPrevious = mainPrevious;
            SignalCurrent = signalCurrent;
            SignalPrevious = signalPrevious;
        }

        /// <summary>数据是否完整有效。</summary>
        public bool IsAvailable { get; }

        /// <summary>最近已收盘 MACD K 线（shift=1）的开盘 UTC 时间。</summary>
        public DateTime BarOpenTimeUtc { get; }

        /// <summary>最近已收盘 MACD K 线（shift=1）的收盘 UTC 时间。</summary>
        public DateTime BarCloseTimeUtc { get; }

        /// <summary>最近已收盘 MACD K 线（shift=1）的主线数值。</summary>
        public double MainCurrent { get; }

        /// <summary>前一根已收盘 MACD K 线（shift=2）的主线数值。</summary>
        public double MainPrevious { get; }

        /// <summary>最近已收盘 MACD K 线（shift=1）的信号线数值。</summary>
        public double SignalCurrent { get; }

        /// <summary>前一根已收盘 MACD K 线（shift=2）的信号线数值。</summary>
        public double SignalPrevious { get; }

        /// <summary>表示数据未就绪的空快照。</summary>
        public static ClosedMacdBarSnapshot Unavailable => new ClosedMacdBarSnapshot(
            false,
            DateTime.MinValue,
            DateTime.MinValue,
            double.NaN,
            double.NaN,
            double.NaN,
            double.NaN);
    }

    /// <summary>
    /// 单轮已收盘状态评估结果，供执行层记录日志和决定是否下单。
    /// </summary>
    public readonly struct EvaluationOutcome
    {
        /// <summary>
        /// 初始化评估结果。
        /// </summary>
        /// <param name="signal">本次是否触发做多或做空入场信号。</param>
        /// <param name="signalBarOpenTimeUtc">触发交叉的 MACD 已收盘 K 线开盘 UTC 时间。</param>
        /// <param name="rsiBarOpenTimeUtc">最新已处理图表 K 线开盘 UTC 时间。</param>
        /// <param name="rsiValue">当前已收盘 RSI 数值。</param>
        /// <param name="previousRsiZone">区域变更前的 RSI 区域。</param>
        /// <param name="currentRsiZone">当前已收盘 RSI 区域。</param>
        /// <param name="rsiZoneChanged">本轮是否发生了 RSI 区域切换。</param>
        /// <param name="newlyArmedDirection">本轮是否新登记了等待方向（无新登记时为 None）。</param>
        /// <param name="observedMacdCross">本轮已收盘 MACD 观测到的交叉方向。</param>
        /// <param name="crossSkipReason">若发生 MACD 交叉但未触发开仓信号，记录具体跳过原因。</param>
        /// <param name="pendingSignalAtCross">发生 MACD 交叉检查时状态机所处的等待方向。</param>
        /// <param name="hasMacdBarUpdate">本轮是否处理了新的已收盘 MACD K 线。</param>
        /// <param name="macdState">本根已收盘 MACD K 线的金叉/死叉/延续状态。</param>
        /// <param name="macdMainPrevious">前一根已收盘 MACD 主线数值。</param>
        /// <param name="macdSignalPrevious">前一根已收盘 MACD 信号线数值。</param>
        /// <param name="macdMainCurrent">当前已收盘 MACD 主线数值。</param>
        /// <param name="macdSignalCurrent">当前已收盘 MACD 信号线数值。</param>
        public EvaluationOutcome(
            EntrySignalType signal,
            DateTime signalBarOpenTimeUtc,
            DateTime rsiBarOpenTimeUtc,
            double rsiValue,
            RsiZone previousRsiZone,
            RsiZone currentRsiZone,
            bool rsiZoneChanged,
            PendingSignalDirection newlyArmedDirection,
            MacdCrossDirection observedMacdCross = MacdCrossDirection.None,
            MacdCrossSkipReason crossSkipReason = MacdCrossSkipReason.None,
            PendingSignalDirection pendingSignalAtCross = PendingSignalDirection.None,
            bool hasMacdBarUpdate = false,
            MacdRelationState macdState = MacdRelationState.Unknown,
            double macdMainPrevious = 0.0,
            double macdSignalPrevious = 0.0,
            double macdMainCurrent = 0.0,
            double macdSignalCurrent = 0.0)
        {
            Signal = signal;
            SignalBarOpenTimeUtc = signalBarOpenTimeUtc;
            RsiBarOpenTimeUtc = rsiBarOpenTimeUtc;
            RsiValue = rsiValue;
            PreviousRsiZone = previousRsiZone;
            CurrentRsiZone = currentRsiZone;
            RsiZoneChanged = rsiZoneChanged;
            NewlyArmedDirection = newlyArmedDirection;
            ObservedMacdCross = observedMacdCross;
            CrossSkipReason = crossSkipReason;
            PendingSignalAtCross = pendingSignalAtCross;
            HasMacdBarUpdate = hasMacdBarUpdate;
            MacdState = macdState;
            MacdMainPrevious = macdMainPrevious;
            MacdSignalPrevious = macdSignalPrevious;
            MacdMainCurrent = macdMainCurrent;
            MacdSignalCurrent = macdSignalCurrent;
        }

        /// <summary>本次触发的入场信号类型。</summary>
        public EntrySignalType Signal { get; }

        /// <summary>触发 MACD 交叉的 K 线开盘 UTC 时间。</summary>
        public DateTime SignalBarOpenTimeUtc { get; }

        /// <summary>最新已处理的图表 K 线开盘 UTC 时间。</summary>
        public DateTime RsiBarOpenTimeUtc { get; }

        /// <summary>当前已收盘 RSI 数值。</summary>
        public double RsiValue { get; }

        /// <summary>变更前的 RSI 区域。</summary>
        public RsiZone PreviousRsiZone { get; }

        /// <summary>当前已收盘 RSI 区域。</summary>
        public RsiZone CurrentRsiZone { get; }

        /// <summary>本轮是否发生了 RSI 区域变化。</summary>
        public bool RsiZoneChanged { get; }

        /// <summary>本轮新登记的等待信号方向；未新登记时为 None。</summary>
        public PendingSignalDirection NewlyArmedDirection { get; }

        /// <summary>本轮已收盘 MACD 观测到的交叉方向。</summary>
        public MacdCrossDirection ObservedMacdCross { get; }

        /// <summary>已收盘 MACD 发生交叉但未触发开仓的具体原因。</summary>
        public MacdCrossSkipReason CrossSkipReason { get; }

        /// <summary>检查 MACD 交叉时状态机当前的等待方向。</summary>
        public PendingSignalDirection PendingSignalAtCross { get; }

        /// <summary>本轮是否处理了新的已收盘 MACD K 线。</summary>
        public bool HasMacdBarUpdate { get; }

        /// <summary>本根已收盘 MACD K 线的金叉/死叉/延续状态。</summary>
        public MacdRelationState MacdState { get; }

        /// <summary>前一根已收盘 MACD 主线数值。</summary>
        public double MacdMainPrevious { get; }

        /// <summary>前一根已收盘 MACD 信号线数值。</summary>
        public double MacdSignalPrevious { get; }

        /// <summary>当前已收盘 MACD 主线数值。</summary>
        public double MacdMainCurrent { get; }

        /// <summary>当前已收盘 MACD 信号线数值。</summary>
        public double MacdSignalCurrent { get; }

        /// <summary>本轮评估是否包含任意可观测事件（信号、区域切换、新登记等待或新的已收盘 MACD 状态）。</summary>
        public bool HasActivity =>
            Signal != EntrySignalType.None ||
            RsiZoneChanged ||
            NewlyArmedDirection != PendingSignalDirection.None ||
            ObservedMacdCross != MacdCrossDirection.None ||
            HasMacdBarUpdate;

        /// <summary>无任何状态变化或信号的默认结果。</summary>
        public static EvaluationOutcome Empty => new EvaluationOutcome(
            EntrySignalType.None,
            DateTime.MinValue,
            DateTime.MinValue,
            0.0,
            RsiZone.Unknown,
            RsiZone.Unknown,
            false,
            PendingSignalDirection.None);
    }
}
