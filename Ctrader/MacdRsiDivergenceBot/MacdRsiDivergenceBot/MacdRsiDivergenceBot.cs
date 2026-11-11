using System;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Indicators;

namespace cAlgo.Robots
{
    /// <summary>
    /// MACD + RSI 双指标背离自动交易机器人（单文件版，背离判定逻辑内嵌，不依赖单独指标）。
    /// 判定口径与 MacdRsiDivergence 指标完全一致：已收盘 K 线确认摆动高/低点，比较相邻同类摆动点，
    /// 底背离 = 价格创新低而 MACD 主线和/或 RSI 抬高；顶背离 = 价格创新高而指标降低（全部严格比较）。
    /// 摆动点需右侧 RightBars 根已收盘 K 线确认，信号确认后在下一根 K 线按市价执行。
    /// 启动时先静默回放历史摆动点建立状态，不对历史信号下单；每个摆动点只判定一次，不会重复开仓。
    /// 类型码：1 = 仅 MACD 背离，2 = 仅 RSI 背离，3 = 双指标共振，隐藏背离加 10；
    /// Min Confluence 按基础码（隐藏背离取 code-10）过滤，只交易达到门槛的信号。
    /// </summary>
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class MacdRsiDivergenceBot : Robot
    {
        private const string DefaultLabel = "MacdRsiDivergenceBot";

        /// <summary>每次开仓手数（手）。</summary>
        [Parameter("Volume (Lots)", DefaultValue = 0.01, MinValue = 0.01, Step = 0.01, Group = "Trade")]
        public double VolumeInLots { get; set; }

        /// <summary>止损距离（点，Pips）；0 表示不设置止损。</summary>
        [Parameter("Stop Loss (Pips)", DefaultValue = 300, MinValue = 0, Step = 1, Group = "Trade")]
        public double StopLossPips { get; set; }

        /// <summary>止盈距离（点，Pips）；0 表示不设置止盈。</summary>
        [Parameter("Take Profit (Pips)", DefaultValue = 450, MinValue = 0, Step = 1, Group = "Trade")]
        public double TakeProfitPips { get; set; }

        /// <summary>本机器人持仓与订单的标签，用于识别自己的仓位。</summary>
        [Parameter("Label", DefaultValue = DefaultLabel, Group = "Trade")]
        public string Label { get; set; }

        /// <summary>允许开仓的最大点差（点，Pips）；0 表示不限制。</summary>
        [Parameter("Max Spread (Pips)", DefaultValue = 0, MinValue = 0, Step = 0.1, Group = "Trade")]
        public double MaxSpreadPips { get; set; }

        /// <summary>最低共振门槛（基础类型码 1–3）：3 = 只交易双指标共振信号，2 = RSI 或共振，1 = 任何背离。</summary>
        [Parameter("Min Confluence", DefaultValue = 3, MinValue = 1, MaxValue = 3, Group = "Trade")]
        public int MinConfluence { get; set; }

        /// <summary>出现反向信号时是否先平掉本标签的反向持仓（平仓后本次不再反手开仓）。</summary>
        [Parameter("Close On Opposite Signal", DefaultValue = false, Group = "Trade")]
        public bool CloseOnOpposite { get; set; }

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

        /// <summary>true = MACD 与 RSI 必须同时背离（共振）才产生信号；false = 任一背离即产生信号。</summary>
        [Parameter("Require Both (Confluence)", DefaultValue = true, Group = "Pivot & Divergence")]
        public bool RequireBoth { get; set; }

        /// <summary>是否同时检测隐藏背离（趋势延续型），默认关闭。</summary>
        [Parameter("Include Hidden", DefaultValue = false, Group = "Pivot & Divergence")]
        public bool IncludeHidden { get; set; }

        /// <summary>是否在图表上绘制信号图标与背离连线（回测可视化用，不影响交易）。</summary>
        [Parameter("Draw Lines & Icons", DefaultValue = true, Group = "Display")]
        public bool DrawLines { get; set; }

        // MACD 内置指标（使用其 MACD 主线参与背离判定）
        private MacdCrossOver _macd;
        // RSI 内置指标
        private RelativeStrengthIndex _rsi;
        // 开仓手数换算后的交易量（品种最小单位）
        private double _volumeInUnits;
        // 下一个待确认的摆动点下标，保证每个摆动点只判定一次
        private int _nextPivotIndex;
        // 上一个已确认的摆动低点下标，-1 表示还没有
        private int _previousLowPivot = -1;
        // 上一个已确认的摆动高点下标，-1 表示还没有
        private int _previousHighPivot = -1;

        /// <summary>启动：校验参数、换算交易量、创建指标，并静默回放历史摆动点（不对历史信号下单）。</summary>
        protected override void OnStart()
        {
            if (!(MacdShortCycle < MacdLongCycle))
            {
                Print("MACD 参数无效：Short Cycle 必须小于 Long Cycle。");
                Stop();
                return;
            }

            _volumeInUnits = Symbol.QuantityToVolumeInUnits(VolumeInLots);
            _macd = Indicators.MacdCrossOver(MacdLongCycle, MacdShortCycle, MacdSignalPeriod);
            _rsi = Indicators.RelativeStrengthIndex(Bars.ClosePrices, RsiPeriod);
            _nextPivotIndex = LeftBars;
            PrimeHistoricalPivots();
            Print("启动完成：已回放历史摆动点至下标 {0}，后续新确认信号才会交易。", _nextPivotIndex);
        }

        /// <summary>每根新 K 线推进摆动点确认，并对新确认的背离信号执行交易。</summary>
        protected override void OnBar()
        {
            int newestConfirmable = Bars.Count - 2 - RightBars;
            while (_nextPivotIndex <= newestConfirmable)
            {
                CheckPivot(_nextPivotIndex, true);
                _nextPivotIndex++;
            }
        }

        /// <summary>静默处理启动前已经可以确认的全部历史摆动点，只更新配对状态，不发出交易。</summary>
        private void PrimeHistoricalPivots()
        {
            int newestConfirmable = Bars.Count - 2 - RightBars;
            while (_nextPivotIndex <= newestConfirmable)
            {
                CheckPivot(_nextPivotIndex, false);
                _nextPivotIndex++;
            }
        }

        /// <summary>检查指定下标是否为摆动高点或低点，并与上一个同类摆动点配对评估。</summary>
        /// <param name="pivotIndex">待确认的摆动点下标，其左右邻域均已收盘。</param>
        /// <param name="allowTrade">是否允许对本次信号下单（历史回放时为 false）。</param>
        private void CheckPivot(int pivotIndex, bool allowTrade)
        {
            if (IsPivotLow(pivotIndex))
            {
                if (_previousLowPivot >= 0 && pivotIndex - _previousLowPivot >= MinPivotDistance)
                {
                    int code = EvaluatePair(true, pivotIndex, _previousLowPivot);
                    if (code > 0)
                        OnSignal(true, pivotIndex, _previousLowPivot, code, allowTrade);
                }
                _previousLowPivot = pivotIndex;
            }

            if (IsPivotHigh(pivotIndex))
            {
                if (_previousHighPivot >= 0 && pivotIndex - _previousHighPivot >= MinPivotDistance)
                {
                    int code = EvaluatePair(false, pivotIndex, _previousHighPivot);
                    if (code > 0)
                        OnSignal(false, pivotIndex, _previousHighPivot, code, allowTrade);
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

        /// <summary>信号落点：记录日志、绘制图表对象，并在允许交易时执行下单逻辑。</summary>
        /// <param name="bullish">true = 底背离（买入方向）；false = 顶背离（卖出方向）。</param>
        /// <param name="newerPivot">较新摆动点下标。</param>
        /// <param name="olderPivot">较旧摆动点下标。</param>
        /// <param name="code">类型码。</param>
        /// <param name="allowTrade">是否执行交易（历史回放为 false）。</param>
        private void OnSignal(bool bullish, int newerPivot, int olderPivot, int code, bool allowTrade)
        {
            Print("{0}背离信号：摆动点 {1}，类型码 {2}，价格 {3}",
                bullish ? "底" : "顶",
                Bars.OpenTimes[newerPivot],
                code,
                bullish ? Bars.LowPrices[newerPivot] : Bars.HighPrices[newerPivot]);

            if (DrawLines)
                DrawSignalObjects(bullish, newerPivot, olderPivot);

            if (allowTrade)
                TryTrade(bullish, code, newerPivot);
        }

        /// <summary>
        /// 执行交易：先过共振门槛与点差过滤；同方向已有本标签持仓时不开新仓；
        /// 反向持仓仅在 CloseOnOpposite 打开时平仓，且平仓后本次不反手。
        /// 每笔下单与平仓都检查返回结果并记录失败原因。
        /// </summary>
        /// <param name="bullish">true = 买入方向；false = 卖出方向。</param>
        /// <param name="code">类型码（隐藏背离为基础码 + 10）。</param>
        /// <param name="pivotIndex">信号摆动点下标，用于日志定位。</param>
        private void TryTrade(bool bullish, int code, int pivotIndex)
        {
            int baseCode = code > 10 ? code - 10 : code;
            if (baseCode < MinConfluence)
            {
                Print("信号类型码 {0} 低于门槛 {1}，跳过开仓。", code, MinConfluence);
                return;
            }

            if (MaxSpreadPips > 0)
            {
                double spreadPips = Symbol.Spread / Symbol.PipSize;
                if (spreadPips > MaxSpreadPips)
                {
                    Print("当前点差 {0:F1} 点超过上限 {1} 点，跳过开仓。", spreadPips, MaxSpreadPips);
                    return;
                }
            }

            TradeType direction = bullish ? TradeType.Buy : TradeType.Sell;
            var own = Positions.FindAll(Label, SymbolName);
            if (own.Any(position => position.TradeType == direction))
            {
                Print("已持有同方向仓位，跳过开仓。摆动点 {0}。", Bars.OpenTimes[pivotIndex]);
                return;
            }

            var opposite = own.Where(position => position.TradeType != direction).ToArray();
            if (opposite.Length > 0)
            {
                if (!CloseOnOpposite)
                {
                    Print("已持有反向仓位且未开启反向平仓，跳过开仓。摆动点 {0}。", Bars.OpenTimes[pivotIndex]);
                    return;
                }

                foreach (var position in opposite)
                {
                    var closeResult = ClosePosition(position);
                    if (!closeResult.IsSuccessful)
                        Print("反向平仓失败：仓位 {0}，错误 {1}。", position.Id, closeResult.Error);
                }
                return;
            }

            double? stopLoss = StopLossPips > 0 ? StopLossPips : (double?)null;
            double? takeProfit = TakeProfitPips > 0 ? TakeProfitPips : (double?)null;
            var result = ExecuteMarketOrder(direction, SymbolName, _volumeInUnits, Label, stopLoss, takeProfit);
            if (!result.IsSuccessful)
            {
                Print("开仓失败：方向 {0}，类型码 {1}，摆动点 {2}，错误 {3}。",
                    direction, code, Bars.OpenTimes[pivotIndex], result.Error);
                return;
            }

            Print("开仓成功：方向 {0}，成交价 {1}，类型码 {2}，摆动点 {3}。",
                direction, result.Position.EntryPrice, code, Bars.OpenTimes[pivotIndex]);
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

            Chart.DrawTrendLine("MRDivBot_" + tag + "_Line_" + stamp,
                Bars.OpenTimes[olderPivot], olderPrice,
                Bars.OpenTimes[newerPivot], newerPrice,
                color, 1, LineStyle.Dots);

            Chart.DrawIcon("MRDivBot_" + tag + "_Icon_" + stamp,
                bullish ? ChartIconType.UpArrow : ChartIconType.DownArrow,
                Bars.OpenTimes[newerPivot], newerPrice, color);
        }
    }
}
