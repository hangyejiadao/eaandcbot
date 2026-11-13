using System;
using System.Collections.Generic;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Indicators;
using MacdRsiDivergence.Core;

namespace cAlgo.Robots
{
    /// <summary>
    /// MACD + RSI 双指标背离自动交易机器人（执行层）。
    /// 背离判定全部在核心层（MacdRsiDivergence.Core），与 MacdRsiDivergence 指标共用同一套口径：
    /// 已收盘 K 线确认摆动高/低点，比较相邻同类摆动点，底背离 = 价格创新低而 MACD 主线和/或 RSI 抬高；
    /// 顶背离 = 价格创新高而指标降低（全部严格比较）。摆动点需右侧 RightBars 根已收盘 K 线确认，
    /// 信号确认后在下一根 K 线按市价执行。启动时先静默回放历史摆动点建立状态，不对历史信号下单。
    /// 类型码：1 = 仅 MACD 背离，2 = 仅 RSI 背离，3 = 双指标共振，隐藏背离加 10；
    /// Min Confluence 按基础码（隐藏背离取 code-10）过滤，只交易达到门槛的信号。
    /// 移动止损为分档阶梯式：盈利达第 1 档触发点 → 止损移到第 1 档锁定位置；达第 2 档 → 移到第 2 档，
    /// 依次类推，由 TrailingStopManager 在每个 tick 上推进（只上移不下移）。
    /// </summary>
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class MacdRsiDivergenceBot : Robot
    {
        private const string DefaultLabel = "MacdRsiDivergenceBot";

        /// <summary>每次开仓手数（手）。</summary>
        [Parameter("Volume (Lots)", DefaultValue = 0.01, MinValue = 0.01, Step = 0.01, Group = "Trade")]
        public double VolumeInLots { get; set; }

        /// <summary>止损距离（点，Pips）；0 表示不设置初始止损（移动止损仍可后续接管）。</summary>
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

        /// <summary>是否启用分档移动止损。</summary>
        [Parameter("Enable Trailing Stop", DefaultValue = true, Group = "Trailing Stop")]
        public bool UseTrailingStop { get; set; }

        /// <summary>第 1 档触发盈利（点）；盈利达到该值时把止损移到第 1 档锁定位置。0 = 关闭本档。</summary>
        [Parameter("Tier 1 Trigger (Pips)", DefaultValue = 100, MinValue = 0, Step = 10, Group = "Trailing Stop")]
        public double TrailingTier1TriggerPips { get; set; }

        /// <summary>第 1 档止损锁定位置（点，相对开仓价向盈利方向；0 = 保本，负数 = 收窄亏损）。须小于本档触发值。</summary>
        [Parameter("Tier 1 Lock (Pips)", DefaultValue = 0, MinValue = -10000, Step = 10, Group = "Trailing Stop")]
        public double TrailingTier1LockPips { get; set; }

        /// <summary>第 2 档触发盈利（点）；0 = 关闭本档。</summary>
        [Parameter("Tier 2 Trigger (Pips)", DefaultValue = 200, MinValue = 0, Step = 10, Group = "Trailing Stop")]
        public double TrailingTier2TriggerPips { get; set; }

        /// <summary>第 2 档止损锁定位置（点）。须小于本档触发值且大于第 1 档锁定值。</summary>
        [Parameter("Tier 2 Lock (Pips)", DefaultValue = 100, MinValue = -10000, Step = 10, Group = "Trailing Stop")]
        public double TrailingTier2LockPips { get; set; }

        /// <summary>第 3 档触发盈利（点）；0 = 关闭本档。</summary>
        [Parameter("Tier 3 Trigger (Pips)", DefaultValue = 300, MinValue = 0, Step = 10, Group = "Trailing Stop")]
        public double TrailingTier3TriggerPips { get; set; }

        /// <summary>第 3 档止损锁定位置（点）。须小于本档触发值且大于第 2 档锁定值。</summary>
        [Parameter("Tier 3 Lock (Pips)", DefaultValue = 200, MinValue = -10000, Step = 10, Group = "Trailing Stop")]
        public double TrailingTier3LockPips { get; set; }

        /// <summary>第 4 档触发盈利（点）；0 = 关闭本档，需要更多档位可按同样规律在代码中增补。</summary>
        [Parameter("Tier 4 Trigger (Pips)", DefaultValue = 400, MinValue = 0, Step = 10, Group = "Trailing Stop")]
        public double TrailingTier4TriggerPips { get; set; }

        /// <summary>第 4 档止损锁定位置（点）。须小于本档触发值且大于第 3 档锁定值。</summary>
        [Parameter("Tier 4 Lock (Pips)", DefaultValue = 300, MinValue = -10000, Step = 10, Group = "Trailing Stop")]
        public double TrailingTier4LockPips { get; set; }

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
        // 核心层扫描引擎（持有摆动点配对状态）
        private DivergenceEngine _engine;
        // 核心层数据源（适配本机器人的价格与指标序列）
        private IDivergenceDataSource _dataSource;
        // 分档移动止损管理器；未启用或无有效档位时为 null
        private TrailingStopManager _trailingStop;

        /// <summary>启动：校验参数、换算交易量、装配核心层引擎、初始化移动止损，并静默回放历史摆动点（不对历史信号下单）。</summary>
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
            _dataSource = new DataSeriesDataSource(Bars.HighPrices, Bars.LowPrices, _macd.MACD, _rsi.Result);
            _engine = new DivergenceEngine(new DivergenceSettings
            {
                LeftBars = LeftBars,
                RightBars = RightBars,
                MinPivotDistance = MinPivotDistance,
                RequireBoth = RequireBoth,
                IncludeHidden = IncludeHidden
            });

            SetupTrailingStop();
            PrimeHistoricalPivots();
            Print("启动完成：已回放历史摆动点至下标 {0}，后续新确认信号才会交易。", _engine.NextPivotIndex);
        }

        /// <summary>每根新 K 线驱动核心层引擎推进摆动点确认，并对新确认的背离信号执行交易。</summary>
        protected override void OnBar()
        {
            int newestConfirmable = Bars.Count - 2 - RightBars;
            _engine.Advance(_dataSource, newestConfirmable, signal => OnSignal(signal, true));
        }

        /// <summary>每个 tick 推进分档移动止损（未启用时直接返回）。</summary>
        protected override void OnTick()
        {
            if (_trailingStop != null)
                _trailingStop.Update(this, Label, SymbolName);
        }

        /// <summary>整理四档移动止损参数：跳过关闭/无效档位，按触发值升序、锁定值严格递增组装管理器。</summary>
        private void SetupTrailingStop()
        {
            if (!UseTrailingStop)
                return;

            var tiers = new List<TrailingTier>();
            AddTier(tiers, 1, TrailingTier1TriggerPips, TrailingTier1LockPips);
            AddTier(tiers, 2, TrailingTier2TriggerPips, TrailingTier2LockPips);
            AddTier(tiers, 3, TrailingTier3TriggerPips, TrailingTier3LockPips);
            AddTier(tiers, 4, TrailingTier4TriggerPips, TrailingTier4LockPips);
            tiers.Sort((a, b) => a.TriggerPips.CompareTo(b.TriggerPips));
            for (int i = tiers.Count - 1; i > 0; i--)
            {
                if (tiers[i].LockPips <= tiers[i - 1].LockPips)
                {
                    Print("移动止损档位无效：触发 {0} 点的锁定 {1} 点不大于前一档锁定 {2} 点，已忽略该档。",
                        tiers[i].TriggerPips, tiers[i].LockPips, tiers[i - 1].LockPips);
                    tiers.RemoveAt(i);
                }
            }

            if (tiers.Count == 0)
            {
                Print("移动止损已启用但没有有效档位，本次不生效。");
                return;
            }
            _trailingStop = new TrailingStopManager(tiers, message => Print(message));
            Print("移动止损已启用，共 {0} 档。", tiers.Count);
        }

        /// <summary>收集一档移动止损参数：触发值 ≤ 0 视为关闭；锁定值必须小于触发值，否则该档必然无法生效、忽略并告警。</summary>
        /// <param name="tiers">档位收集列表。</param>
        /// <param name="number">档位序号（仅用于日志）。</param>
        /// <param name="triggerPips">触发盈利（点）。</param>
        /// <param name="lockPips">止损锁定位置（点）。</param>
        private void AddTier(List<TrailingTier> tiers, int number, double triggerPips, double lockPips)
        {
            if (triggerPips <= 0)
                return;
            if (lockPips >= triggerPips)
            {
                Print("移动止损第 {0} 档无效：锁定 {1} 点必须小于触发 {2} 点，已忽略该档。", number, lockPips, triggerPips);
                return;
            }
            tiers.Add(new TrailingTier { TriggerPips = triggerPips, LockPips = lockPips });
        }

        /// <summary>静默处理启动前已经可以确认的全部历史摆动点：只更新配对状态并绘制，不发出交易。</summary>
        private void PrimeHistoricalPivots()
        {
            int newestConfirmable = Bars.Count - 2 - RightBars;
            _engine.Advance(_dataSource, newestConfirmable, signal => OnSignal(signal, false));
        }

        /// <summary>信号落点：记录日志、绘制图表对象，并在允许交易时执行下单逻辑。</summary>
        /// <param name="signal">核心层发出的背离信号。</param>
        /// <param name="allowTrade">是否执行交易（历史回放为 false）。</param>
        private void OnSignal(DivergenceSignal signal, bool allowTrade)
        {
            int newerPivot = signal.NewerIndex;
            Print("{0}背离信号：摆动点 {1}，类型码 {2}，价格 {3}",
                signal.Bullish ? "底" : "顶",
                Bars.OpenTimes[newerPivot],
                signal.Code,
                signal.Bullish ? Bars.LowPrices[newerPivot] : Bars.HighPrices[newerPivot]);

            if (DrawLines)
                DrawSignalObjects(signal.Bullish, newerPivot, signal.OlderIndex);

            if (allowTrade)
                TryTrade(signal.Bullish, signal.Code, newerPivot);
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
