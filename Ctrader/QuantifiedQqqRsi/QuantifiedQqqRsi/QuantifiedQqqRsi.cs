using System;
using cAlgo.API;
using cAlgo.API.Indicators;

namespace cAlgo.Robots
{
    /// <summary>
    /// QuantifiedStrategies.com 在 X 上发布的 4 条 QQQ 日线策略（2026-11-26 帖子）的 cTrader 复刻版，
    /// 用参数 Strategy 选择其中一条运行；策略规则与帖子自述回测数据见同目录 README.md。
    /// 四条均为仅做多、单仓、无止损止盈的均值回归规则，出场完全由规则触发：
    /// S1 RSI+EMA+滚动VWAP 三过滤（RSI(3) 小于 22、EMA(100) 高于 5 日前、收盘低于 10 日滚动 VWAP 至少 1%）；
    /// S2 Cutler RSI(3) 下穿 10 反转；S3 RSI(14)+Williams %R 双超卖均值回归；S4 同族放宽阈值版。
    /// 成交口径：信号一律在 K 线收盘（Last(1)）判定；原规则「次日开盘买入」由 OnBar 开盘执行市价单实现；
    /// 原规则「收盘出场」在 cTrader 无收盘价成交原语，统一以信号次日开盘平仓近似（详见 README）。
    /// </summary>
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess, AddIndicators = true)]
    public class QuantifiedQqqRsi : Robot
    {
        private const string DefaultLabel = "QuantifiedQqqRsi";

        /// <summary>
        /// 要运行的策略编号，对应帖子中的四条策略
        /// </summary>
        public enum StrategyMode
        {
            /// <summary>
            /// 策略一：RSI + EMA + 滚动 VWAP 三过滤
            /// </summary>
            S1_RsiEmaVwap,

            /// <summary>
            /// 策略二：Cutler RSI 反转
            /// </summary>
            S2_CutlerReversal,

            /// <summary>
            /// 策略三：RSI + Williams %R 均值回归（严阈值）
            /// </summary>
            S3_RsiWilliamsMeanReversion,

            /// <summary>
            /// 策略四：RSI + Williams %R（宽阈值）
            /// </summary>
            S4_RsiWilliams
        }

        private RelativeStrengthIndex _rsiShort;
        private RelativeStrengthIndex _rsiLong;
        private ExponentialMovingAverage _ema;

        /// <summary>
        /// 开仓那根 K 线出现时的 Bars.Count，用于策略一「入场次日起才检查出场」的判定；
        /// 重启接管已有仓位时重置为接管时刻（近似处理，见 OnStart 注释）
        /// </summary>
        private int _entryBarCount = -1;

        /// <summary>
        /// 选择要运行的策略（四条规则互斥，一次只跑一条）
        /// </summary>
        [Parameter("Strategy", DefaultValue = StrategyMode.S1_RsiEmaVwap, Group = "General")]
        public StrategyMode Mode { get; set; }

        /// <summary>
        /// 开仓手数（帖子未给仓位规则，仅给逐笔统计，回测权益曲线无法按帖子复现，仓位自定）
        /// </summary>
        [Parameter("Volume (Lots)", DefaultValue = 1.0, MinValue = 0.01, Step = 0.01, Group = "General")]
        public double VolumeInLots { get; set; }

        /// <summary>
        /// 持仓标签，用于识别本策略自己的仓位
        /// </summary>
        [Parameter("Label", DefaultValue = DefaultLabel, Group = "General")]
        public string Label { get; set; }

        /// <summary>
        /// 策略一 RSI 周期（帖子为 3，Wilder 平滑，即 cTrader 内置 RSI）
        /// </summary>
        [Parameter("S1 RSI Period", DefaultValue = 3, MinValue = 2, Group = "S1 RSI+EMA+VWAP")]
        public int S1RsiPeriod { get; set; }

        /// <summary>
        /// 策略一开仓要求 RSI 小于该值（帖子为 22）
        /// </summary>
        [Parameter("S1 RSI Buy Below", DefaultValue = 22, MinValue = 1, MaxValue = 99, Group = "S1 RSI+EMA+VWAP")]
        public int S1RsiBuyBelow { get; set; }

        /// <summary>
        /// 策略一出场要求 RSI 大于该值（帖子为 55，入场次日起检查）
        /// </summary>
        [Parameter("S1 RSI Exit Above", DefaultValue = 55, MinValue = 1, MaxValue = 99, Group = "S1 RSI+EMA+VWAP")]
        public int S1RsiExitAbove { get; set; }

        /// <summary>
        /// 策略一趋势过滤的 EMA 周期（帖子为 100）
        /// </summary>
        [Parameter("S1 EMA Period", DefaultValue = 100, MinValue = 10, Group = "S1 RSI+EMA+VWAP")]
        public int S1EmaPeriod { get; set; }

        /// <summary>
        /// 策略一要求当前 EMA 高于多少根 K 线之前的 EMA（帖子为 5 个交易日）
        /// </summary>
        [Parameter("S1 EMA Lookback Bars", DefaultValue = 5, MinValue = 1, Group = "S1 RSI+EMA+VWAP")]
        public int S1EmaLookback { get; set; }

        /// <summary>
        /// 策略一滚动 VWAP 的窗口天数（帖子为 10）
        /// </summary>
        [Parameter("S1 VWAP Period", DefaultValue = 10, MinValue = 2, Group = "S1 RSI+EMA+VWAP")]
        public int S1VwapPeriod { get; set; }

        /// <summary>
        /// 策略一要求收盘价低于滚动 VWAP 的百分比（帖子为至少 1%）
        /// </summary>
        [Parameter("S1 VWAP Discount %", DefaultValue = 1.0, MinValue = 0, Step = 0.1, Group = "S1 RSI+EMA+VWAP")]
        public double S1VwapDiscountPercent { get; set; }

        /// <summary>
        /// 策略二 Cutler RSI 周期（帖子为 3；Cutler 版用简单平均而非 Wilder 平滑，代码内自算）
        /// </summary>
        [Parameter("S2 Cutler RSI Period", DefaultValue = 3, MinValue = 2, Group = "S2 Cutler Reversal")]
        public int S2CutlerPeriod { get; set; }

        /// <summary>
        /// 策略二 Cutler RSI 下穿该值时买入（帖子为下穿 10）
        /// </summary>
        [Parameter("S2 Buy Cross Below", DefaultValue = 10, MinValue = 1, MaxValue = 99, Group = "S2 Cutler Reversal")]
        public int S2BuyBelow { get; set; }

        /// <summary>
        /// 策略三/四共用的 RSI 周期（帖子为 14）
        /// </summary>
        [Parameter("RSI Period (S3/S4)", DefaultValue = 14, MinValue = 2, Group = "S3/S4 Shared")]
        public int LongRsiPeriod { get; set; }

        /// <summary>
        /// 策略三/四共用的 Williams %R 周期（帖子为 14；代码内按最高/最低价自算）
        /// </summary>
        [Parameter("Williams Period (S3/S4)", DefaultValue = 14, MinValue = 2, Group = "S3/S4 Shared")]
        public int WilliamsPeriod { get; set; }

        /// <summary>
        /// 策略三开仓要求 RSI 小于该值（帖子为 28）
        /// </summary>
        [Parameter("S3 RSI Buy Below", DefaultValue = 28, MinValue = 1, MaxValue = 99, Group = "S3 Mean Reversion")]
        public int S3RsiBuyBelow { get; set; }

        /// <summary>
        /// 策略三开仓要求 Williams %R 小于该值（帖子为 -70）
        /// </summary>
        [Parameter("S3 Williams Buy Below", DefaultValue = -70, MinValue = -100, MaxValue = 0, Group = "S3 Mean Reversion")]
        public int S3WilliamsBuyBelow { get; set; }

        /// <summary>
        /// 策略三出场要求 RSI 达到该值（帖子为 75）
        /// </summary>
        [Parameter("S3 RSI Exit At", DefaultValue = 75, MinValue = 1, MaxValue = 100, Group = "S3 Mean Reversion")]
        public int S3RsiExitAt { get; set; }

        /// <summary>
        /// 策略四开仓要求 RSI 小于该值（帖子为 35）
        /// </summary>
        [Parameter("S4 RSI Buy Below", DefaultValue = 35, MinValue = 1, MaxValue = 99, Group = "S4 RSI+Williams")]
        public int S4RsiBuyBelow { get; set; }

        /// <summary>
        /// 策略四开仓要求 Williams %R 小于该值（帖子为 -90）
        /// </summary>
        [Parameter("S4 Williams Buy Below", DefaultValue = -90, MinValue = -100, MaxValue = 0, Group = "S4 RSI+Williams")]
        public int S4WilliamsBuyBelow { get; set; }

        /// <summary>
        /// 策略四出场要求 RSI 大于该值（帖子为 60）
        /// </summary>
        [Parameter("S4 RSI Exit Above", DefaultValue = 60, MinValue = 1, MaxValue = 99, Group = "S4 RSI+Williams")]
        public int S4RsiExitAbove { get; set; }

        /// <summary>
        /// 初始化指标并接管重启前已存在的本策略仓位。
        /// 接管时入场根计数重置为当前（策略一的「入场次日」口径从接管日起算，与原始入场日可能差一两天）。
        /// 四条策略均为 QQQ 日线设计，挂到其他周期时仅打印提醒、不拦截。
        /// </summary>
        protected override void OnStart()
        {
            _rsiShort = Indicators.RelativeStrengthIndex(Bars.ClosePrices, S1RsiPeriod);
            _rsiLong = Indicators.RelativeStrengthIndex(Bars.ClosePrices, LongRsiPeriod);
            _ema = Indicators.ExponentialMovingAverage(Bars.ClosePrices, S1EmaPeriod);

            if (GetOurPosition() != null)
            {
                _entryBarCount = Bars.Count;
            }

            if (Bars.TimeFrame != TimeFrame.Daily)
            {
                Print("提醒：原策略为 QQQ 日线设计，当前图表周期为 {0}，回测结果口径会不同。", Bars.TimeFrame);
            }
        }

        /// <summary>
        /// 每根 K 线开盘时执行（即上一根收盘信号在此刻成交）：有仓位时按所选策略检查出场，无仓位时检查入场。
        /// </summary>
        protected override void OnBar()
        {
            var position = GetOurPosition();
            if (position != null)
            {
                CheckExit(position);
                return;
            }

            CheckEntry();
        }

        /// <summary>
        /// 按所选策略判定入场信号（全部基于最近收盘 K 线 Last(1)），满足则市价买入（在本根开盘成交，等价于原规则的次日开盘）。
        /// </summary>
        private void CheckEntry()
        {
            bool signal = false;

            switch (Mode)
            {
                case StrategyMode.S1_RsiEmaVwap:
                    signal = CheckEntryS1();
                    break;
                case StrategyMode.S2_CutlerReversal:
                    signal = CheckEntryS2();
                    break;
                case StrategyMode.S3_RsiWilliamsMeanReversion:
                    signal = _rsiLong.Result.Last(1) < S3RsiBuyBelow && WilliamsPercentR(WilliamsPeriod, 1) < S3WilliamsBuyBelow;
                    break;
                case StrategyMode.S4_RsiWilliams:
                    signal = _rsiLong.Result.Last(1) < S4RsiBuyBelow && WilliamsPercentR(WilliamsPeriod, 1) < S4WilliamsBuyBelow;
                    break;
            }

            if (!signal)
            {
                return;
            }

            double volume = Symbol.QuantityToVolumeInUnits(VolumeInLots);
            var result = ExecuteMarketOrder(TradeType.Buy, SymbolName, volume, Label);
            if (result.IsSuccessful)
            {
                _entryBarCount = Bars.Count;
                Print("{0} 开多：入场价 {1}，手数 {2}", Mode, result.Position != null ? result.Position.EntryPrice.ToString() : "?", VolumeInLots);
            }
            else
            {
                Print("{0} 开多失败：{1}", Mode, result.Error);
            }
        }

        /// <summary>
        /// 按所选策略判定出场信号（基于最近收盘 K 线），满足则市价平仓。
        /// 原规则写「收盘出场」的（S1/S3/S4）在 cTrader 中以信号次日开盘平仓近似；S2 原规则本就是次日开盘出场，与此口径一致。
        /// </summary>
        /// <param name="position">当前持仓</param>
        private void CheckExit(Position position)
        {
            bool exit = false;

            switch (Mode)
            {
                case StrategyMode.S1_RsiEmaVwap:
                    exit = Bars.Count >= _entryBarCount + 2 && _rsiShort.Result.Last(1) > S1RsiExitAbove;
                    break;
                case StrategyMode.S2_CutlerReversal:
                    exit = Bars.ClosePrices.Last(1) > Bars.ClosePrices.Last(2);
                    break;
                case StrategyMode.S3_RsiWilliamsMeanReversion:
                    exit = _rsiLong.Result.Last(1) >= S3RsiExitAt;
                    break;
                case StrategyMode.S4_RsiWilliams:
                    exit = _rsiLong.Result.Last(1) > S4RsiExitAbove;
                    break;
            }

            if (exit)
            {
                var result = ClosePosition(position);
                if (result.IsSuccessful)
                {
                    Print("{0} 规则出场平仓", Mode);
                }
                else
                {
                    Print("{0} 平仓失败：{1}", Mode, result.Error);
                }
            }
        }

        /// <summary>
        /// 策略一入场判定：RSI 小于阈值、EMA 高于其回看值（趋势向上）、收盘价低于滚动 VWAP 至少设定百分比，三条同时成立。
        /// </summary>
        /// <returns>三条过滤同时满足返回 true</returns>
        private bool CheckEntryS1()
        {
            double rsi = _rsiShort.Result.Last(1);
            double emaNow = _ema.Result.Last(1);
            double emaAgo = _ema.Result.Last(1 + S1EmaLookback);
            if (double.IsNaN(rsi) || double.IsNaN(emaNow) || double.IsNaN(emaAgo))
            {
                return false;
            }

            if (rsi >= S1RsiBuyBelow || emaNow <= emaAgo)
            {
                return false;
            }

            double vwap = RollingVwap(S1VwapPeriod);
            if (double.IsNaN(vwap))
            {
                return false;
            }

            double close = Bars.ClosePrices.Last(1);
            return close <= vwap * (1 - S1VwapDiscountPercent / 100.0);
        }

        /// <summary>
        /// 策略二入场判定：Cutler RSI 由上向下穿越阈值（前一根不低于阈值、最近收盘根低于阈值）。
        /// </summary>
        /// <returns>发生下穿返回 true</returns>
        private bool CheckEntryS2()
        {
            if (Bars.Count < S2CutlerPeriod + 4)
            {
                return false;
            }

            double now = CutlerRsi(S2CutlerPeriod, 1);
            double prev = CutlerRsi(S2CutlerPeriod, 2);
            return prev >= S2BuyBelow && now < S2BuyBelow;
        }

        /// <summary>
        /// 计算指定偏移处的 Cutler RSI：涨跌幅用简单平均（涨幅均值/跌幅均值），区别于 Wilder 平滑的内置 RSI。
        /// </summary>
        /// <param name="period">RSI 周期</param>
        /// <param name="shift">偏移：1 表示以最近收盘 K 线结尾，2 表示以其前一根结尾</param>
        /// <returns>Cutler RSI 值（0–100）；窗口内无下跌时返回 100</returns>
        private double CutlerRsi(int period, int shift)
        {
            double gainSum = 0;
            double lossSum = 0;
            for (int i = 0; i < period; i++)
            {
                double current = Bars.ClosePrices.Last(shift + i);
                double previous = Bars.ClosePrices.Last(shift + i + 1);
                double change = current - previous;
                if (change > 0)
                {
                    gainSum += change;
                }
                else
                {
                    lossSum += -change;
                }
            }

            if (lossSum <= 0)
            {
                return 100;
            }

            double rs = (gainSum / period) / (lossSum / period);
            return 100 - 100 / (1 + rs);
        }

        /// <summary>
        /// 计算指定偏移处的 Williams %R：(周期最高价 − 收盘) / (周期最高价 − 周期最低价) × −100，窗口以偏移处 K 线结尾（含该根）。
        /// </summary>
        /// <param name="period">%R 周期</param>
        /// <param name="shift">偏移：1 表示最近收盘 K 线</param>
        /// <returns>Williams %R 值（−100–0）；窗口无波动时返回 −50</returns>
        private double WilliamsPercentR(int period, int shift)
        {
            double highest = double.MinValue;
            double lowest = double.MaxValue;
            for (int i = 0; i < period; i++)
            {
                double high = Bars.HighPrices.Last(shift + i);
                double low = Bars.LowPrices.Last(shift + i);
                if (high > highest)
                {
                    highest = high;
                }

                if (low < lowest)
                {
                    lowest = low;
                }
            }

            if (highest <= lowest)
            {
                return -50;
            }

            double close = Bars.ClosePrices.Last(shift);
            return (highest - close) / (highest - lowest) * -100;
        }

        /// <summary>
        /// 计算滚动 VWAP：最近 N 根已收盘 K 线的 Σ(典型价×tick量) / Σ(tick量)，典型价 = (高+低+收)/3。
        /// 注意 cTrader 的 tick 量是报价跳动次数而非交易所真实成交量，用在 CFD 上只是近似（见 README）。
        /// </summary>
        /// <param name="period">窗口天数</param>
        /// <returns>滚动 VWAP；总量为 0 时返回 NaN</returns>
        private double RollingVwap(int period)
        {
            double pvSum = 0;
            double volSum = 0;
            for (int i = 1; i <= period; i++)
            {
                double typical = (Bars.HighPrices.Last(i) + Bars.LowPrices.Last(i) + Bars.ClosePrices.Last(i)) / 3;
                double volume = Bars.TickVolumes.Last(i);
                pvSum += typical * volume;
                volSum += volume;
            }

            if (volSum <= 0)
            {
                return double.NaN;
            }

            return pvSum / volSum;
        }

        /// <summary>
        /// 查找本策略在当前品种上的多头仓位（四条策略都只持一仓）。
        /// </summary>
        /// <returns>找到返回仓位，否则返回 null</returns>
        private Position GetOurPosition()
        {
            return Positions.Find(Label, SymbolName, TradeType.Buy);
        }
    }
}
