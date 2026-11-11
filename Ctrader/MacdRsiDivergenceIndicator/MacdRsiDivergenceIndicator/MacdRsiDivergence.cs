using System;
using cAlgo.API;
using cAlgo.API.Indicators;

namespace cAlgo.Indicators
{
    /// <summary>
    /// MACD + RSI 双指标背离指标（cTrader 版，与 MQL5 版判定口径一致）。
    /// 在已收盘 K 线上确认价格摆动高/低点，比较相邻同类摆动点：
    /// 底背离 = 价格创新低而 MACD 主线和/或 RSI 抬高；顶背离 = 价格创新高而指标降低。
    /// 摆动点需要右侧 RightBars 根已收盘 K 线确认，信号天然滞后 RightBars 根，确认后不重绘。
    /// 输出说明：BullishSignal/BearishSignal 在信号摆动点处输出价格（其余为 NaN），可直接画点；
    /// BullishType/BearishType 输出类型码（NaN = 无信号）：1 = 仅 MACD 背离，2 = 仅 RSI 背离，
    /// 3 = 双指标共振，隐藏背离在类型码基础上加 10。cBot 可用 Indicators.GetIndicator 引用本指标读取类型码分级处理。
    /// </summary>
    [Indicator(IsOverlay = true, TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class MacdRsiDivergence : Indicator
    {
        /// <summary>MACD 与 RSI 共用的计算价格序列（默认收盘价）。</summary>
        [Parameter("Source", Group = "Indicator")]
        public DataSeries Source { get; set; }

        /// <summary>MACD 慢线周期（根）。</summary>
        [Parameter("MACD Long Cycle", DefaultValue = 26, MinValue = 2, Group = "MACD")]
        public int MacdLongCycle { get; set; }

        /// <summary>MACD 快线周期（根）。</summary>
        [Parameter("MACD Short Cycle", DefaultValue = 12, MinValue = 1, Group = "MACD")]
        public int MacdShortCycle { get; set; }

        /// <summary>MACD 信号线周期（根）。</summary>
        [Parameter("MACD Signal Period", DefaultValue = 9, MinValue = 1, Group = "MACD")]
        public int MacdSignalPeriod { get; set; }

        /// <summary>RSI 周期（根）。</summary>
        [Parameter("RSI Period", DefaultValue = 14, MinValue = 2, Group = "RSI")]
        public int RsiPeriod { get; set; }

        /// <summary>摆动点左侧确认根数（根）。</summary>
        [Parameter("Left Bars", DefaultValue = 5, MinValue = 1, Group = "Pivot & Divergence")]
        public int LeftBars { get; set; }

        /// <summary>摆动点右侧确认根数（根），同时也是信号滞后根数。</summary>
        [Parameter("Right Bars", DefaultValue = 5, MinValue = 1, Group = "Pivot & Divergence")]
        public int RightBars { get; set; }

        /// <summary>两个同类摆动点之间的最小间隔（根），小于此间隔不配对判定。</summary>
        [Parameter("Min Pivot Distance", DefaultValue = 10, MinValue = 1, Group = "Pivot & Divergence")]
        public int MinPivotDistance { get; set; }

        /// <summary>参与判定的最长回溯根数（根），仅用于限制连线与图标的绘制范围。</summary>
        [Parameter("Lookback Bars", DefaultValue = 500, MinValue = 50, Group = "Pivot & Divergence")]
        public int LookbackBars { get; set; }

        /// <summary>true = MACD 与 RSI 必须同时背离（共振）才出信号；false = 任一背离即出信号。</summary>
        [Parameter("Require Both (Confluence)", DefaultValue = true, Group = "Pivot & Divergence")]
        public bool RequireBoth { get; set; }

        /// <summary>是否同时检测隐藏背离（趋势延续型），默认关闭。</summary>
        [Parameter("Include Hidden", DefaultValue = false, Group = "Pivot & Divergence")]
        public bool IncludeHidden { get; set; }

        /// <summary>是否在价格图上绘制背离连线与方向图标。</summary>
        [Parameter("Draw Lines & Icons", DefaultValue = true, Group = "Display")]
        public bool DrawLines { get; set; }

        /// <summary>新信号确认时的提示音文件路径，留空表示不播放。</summary>
        [Parameter("Alert Sound File", DefaultValue = "", Group = "Display")]
        public string AlertSoundFile { get; set; }

        /// <summary>看涨（底）背离标记：在信号摆动低点处输出该 K 线最低价，其余为 NaN。</summary>
        [Output("Bullish Divergence", LineColor = "LimeGreen", PlotType = PlotType.Points, Thickness = 4)]
        public IndicatorDataSeries BullishSignal { get; set; }

        /// <summary>看跌（顶）背离标记：在信号摆动高点处输出该 K 线最高价，其余为 NaN。</summary>
        [Output("Bearish Divergence", LineColor = "Tomato", PlotType = PlotType.Points, Thickness = 4)]
        public IndicatorDataSeries BearishSignal { get; set; }

        /// <summary>看涨背离类型码（透明输出，仅供程序读取）：NaN = 无信号，取值含义见类说明。</summary>
        [Output("Bullish Type", LineColor = "Transparent", PlotType = PlotType.Points, Thickness = 1)]
        public IndicatorDataSeries BullishType { get; set; }

        /// <summary>看跌背离类型码（透明输出，仅供程序读取）：NaN = 无信号，取值含义见类说明。</summary>
        [Output("Bearish Type", LineColor = "Transparent", PlotType = PlotType.Points, Thickness = 1)]
        public IndicatorDataSeries BearishType { get; set; }

        // MACD 内置指标（使用其 MACD 主线参与背离判定）
        private MacdCrossOver _macd;
        // RSI 内置指标
        private RelativeStrengthIndex _rsi;
        // 下一个待确认的摆动点下标，保证每个摆动点只判定一次
        private int _nextPivotIndex;
        // 上一个已确认的摆动低点下标，-1 表示还没有
        private int _previousLowPivot = -1;
        // 上一个已确认的摆动高点下标，-1 表示还没有
        private int _previousHighPivot = -1;

        /// <summary>初始化内置 MACD、RSI 指标与摆动点扫描状态。</summary>
        protected override void Initialize()
        {
            var source = Source ?? Bars.ClosePrices;
            _macd = Indicators.MacdCrossOver(source, MacdLongCycle, MacdShortCycle, MacdSignalPeriod);
            _rsi = Indicators.RelativeStrengthIndex(source, RsiPeriod);
            _nextPivotIndex = LeftBars;
        }

        /// <summary>
        /// 每根 K 线计算时推进摆动点确认：摆动点 p 需要 p + RightBars 根已收盘，
        /// 因此在下标到达 p + RightBars + 1 时才对其判定，保证只使用已收盘 K 线且不重绘。
        /// </summary>
        /// <param name="index">当前正在计算的 K 线下标。</param>
        public override void Calculate(int index)
        {
            int newestConfirmable = index - 1 - RightBars;
            while (_nextPivotIndex <= newestConfirmable)
            {
                CheckPivot(_nextPivotIndex, index);
                _nextPivotIndex++;
            }
        }

        /// <summary>检查指定下标是否为摆动高点或低点，并与上一个同类摆动点配对评估。</summary>
        /// <param name="pivotIndex">待确认的摆动点下标，其左右邻域均已收盘。</param>
        /// <param name="currentIndex">当前计算下标，用于区分历史计算与实时最新信号。</param>
        private void CheckPivot(int pivotIndex, int currentIndex)
        {
            if (IsPivotLow(pivotIndex))
            {
                if (_previousLowPivot >= 0 && pivotIndex - _previousLowPivot >= MinPivotDistance)
                {
                    int code = EvaluatePair(true, pivotIndex, _previousLowPivot);
                    if (code > 0)
                        Emit(true, pivotIndex, _previousLowPivot, code, currentIndex);
                }
                _previousLowPivot = pivotIndex;
            }

            if (IsPivotHigh(pivotIndex))
            {
                if (_previousHighPivot >= 0 && pivotIndex - _previousHighPivot >= MinPivotDistance)
                {
                    int code = EvaluatePair(false, pivotIndex, _previousHighPivot);
                    if (code > 0)
                        Emit(false, pivotIndex, _previousHighPivot, code, currentIndex);
                }
                _previousHighPivot = pivotIndex;
            }
        }

        /// <summary>判断指定下标是否为摆动高点（严格大于左右两侧全部 K 线最高价，相等按非摆动点处理）。</summary>
        /// <param name="index">待判断的 K 线下标。</param>
        /// <returns>是摆动高点返回 true。</returns>
        private bool IsPivotHigh(int index)
        {
            double center = Bars.HighPrices[index];
            for (int i = 1; i <= LeftBars; i++)
            {
                if (Bars.HighPrices[index - i] >= center)
                    return false;
            }
            for (int i = 1; i <= RightBars; i++)
            {
                if (Bars.HighPrices[index + i] >= center)
                    return false;
            }
            return true;
        }

        /// <summary>判断指定下标是否为摆动低点（严格小于左右两侧全部 K 线最低价，相等按非摆动点处理）。</summary>
        /// <param name="index">待判断的 K 线下标。</param>
        /// <returns>是摆动低点返回 true。</returns>
        private bool IsPivotLow(int index)
        {
            double center = Bars.LowPrices[index];
            for (int i = 1; i <= LeftBars; i++)
            {
                if (Bars.LowPrices[index - i] <= center)
                    return false;
            }
            for (int i = 1; i <= RightBars; i++)
            {
                if (Bars.LowPrices[index + i] <= center)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// 评估一对同类摆动点是否构成背离（全部为严格比较，相等一律按不背离处理）：
        /// 常规底背离 = 价格新低更低且指标新低抬高；常规顶背离 = 价格新高更高且指标新高降低；
        /// 隐藏底背离 = 价格新低抬高且指标新低降低；隐藏顶背离 = 价格新高降低且指标新高抬高。
        /// </summary>
        /// <param name="bullish">true = 在摆动低点上找底背离；false = 在摆动高点上找顶背离。</param>
        /// <param name="newerPivot">较新的摆动点下标（信号位置）。</param>
        /// <param name="olderPivot">较旧的摆动点下标。</param>
        /// <returns>类型码：0 = 无背离；1 = 仅 MACD；2 = 仅 RSI；3 = 双指标共振；隐藏背离加 10；要求共振时非 3（或 13）返回 0。</returns>
        private int EvaluatePair(bool bullish, int newerPivot, int olderPivot)
        {
            double macdNewer = _macd.MACD[newerPivot];
            double macdOlder = _macd.MACD[olderPivot];
            double rsiNewer = _rsi.Result[newerPivot];
            double rsiOlder = _rsi.Result[olderPivot];
            if (double.IsNaN(macdNewer) || double.IsNaN(macdOlder) || double.IsNaN(rsiNewer) || double.IsNaN(rsiOlder))
                return 0;

            bool macdDiverges = false;
            bool rsiDiverges = false;
            bool hidden = false;
            if (bullish)
            {
                double priceNewer = Bars.LowPrices[newerPivot];
                double priceOlder = Bars.LowPrices[olderPivot];
                if (priceNewer < priceOlder)
                {
                    macdDiverges = macdNewer > macdOlder;
                    rsiDiverges = rsiNewer > rsiOlder;
                }
                else if (priceNewer > priceOlder && IncludeHidden)
                {
                    hidden = true;
                    macdDiverges = macdNewer < macdOlder;
                    rsiDiverges = rsiNewer < rsiOlder;
                }
            }
            else
            {
                double priceNewer = Bars.HighPrices[newerPivot];
                double priceOlder = Bars.HighPrices[olderPivot];
                if (priceNewer > priceOlder)
                {
                    macdDiverges = macdNewer < macdOlder;
                    rsiDiverges = rsiNewer < rsiOlder;
                }
                else if (priceNewer < priceOlder && IncludeHidden)
                {
                    hidden = true;
                    macdDiverges = macdNewer > macdOlder;
                    rsiDiverges = rsiNewer > rsiOlder;
                }
            }

            int code = 0;
            if (macdDiverges)
                code += 1;
            if (rsiDiverges)
                code += 2;
            if (code == 0)
                return 0;
            if (RequireBoth && code != 3)
                return 0;
            if (hidden)
                code += 10;
            return code;
        }

        /// <summary>落盘一个背离信号：写入输出序列，可选绘制图标与价格连线，并对实时新信号播放提示音。</summary>
        /// <param name="bullish">true = 底背离；false = 顶背离。</param>
        /// <param name="newerPivot">较新摆动点下标（信号位置）。</param>
        /// <param name="olderPivot">较旧摆动点下标（连线起点）。</param>
        /// <param name="code">EvaluatePair 返回的类型码。</param>
        /// <param name="currentIndex">当前计算下标；等于最后一根 K 线且摆动点刚确认时视为实时新信号。</param>
        private void Emit(bool bullish, int newerPivot, int olderPivot, int code, int currentIndex)
        {
            if (bullish)
            {
                BullishSignal[newerPivot] = Bars.LowPrices[newerPivot];
                BullishType[newerPivot] = code;
            }
            else
            {
                BearishSignal[newerPivot] = Bars.HighPrices[newerPivot];
                BearishType[newerPivot] = code;
            }

            if (DrawLines && newerPivot >= Bars.Count - 1 - LookbackBars)
                DrawSignalObjects(bullish, newerPivot, olderPivot);

            bool isFreshSignal = currentIndex == Bars.Count - 1 && newerPivot == currentIndex - 1 - RightBars;
            if (isFreshSignal && !string.IsNullOrWhiteSpace(AlertSoundFile))
                Notifications.PlaySound(AlertSoundFile);
        }

        /// <summary>在价格图上绘制方向图标与连接两个摆动点的背离连线（同名对象重复绘制时由平台覆盖）。</summary>
        /// <param name="bullish">true = 连接两个低点并画上箭头；false = 连接两个高点并画下箭头。</param>
        /// <param name="newerPivot">较新摆动点下标。</param>
        /// <param name="olderPivot">较旧摆动点下标。</param>
        private void DrawSignalObjects(bool bullish, int newerPivot, int olderPivot)
        {
            string tag = bullish ? "Bull" : "Bear";
            double olderPrice = bullish ? Bars.LowPrices[olderPivot] : Bars.HighPrices[olderPivot];
            double newerPrice = bullish ? Bars.LowPrices[newerPivot] : Bars.HighPrices[newerPivot];
            Color color = bullish ? Color.LimeGreen : Color.Tomato;
            string stamp = Bars.OpenTimes[olderPivot].ToString("yyyyMMddHHmmss");

            Chart.DrawTrendLine("MRDiv_" + tag + "_Line_" + stamp,
                Bars.OpenTimes[olderPivot], olderPrice,
                Bars.OpenTimes[newerPivot], newerPrice,
                color, 1, LineStyle.Dots);

            Chart.DrawIcon("MRDiv_" + tag + "_Icon_" + stamp,
                bullish ? ChartIconType.UpArrow : ChartIconType.DownArrow,
                Bars.OpenTimes[newerPivot], newerPrice, color);
        }
    }
}
