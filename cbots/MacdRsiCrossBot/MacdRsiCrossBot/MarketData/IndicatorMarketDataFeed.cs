using System;
using System.Globalization;
using cAlgo.API;
using cAlgo.API.Indicators;
using MacdRsiCrossBot.Core;

namespace cAlgo.Robots.MacdRsiCross.MarketData
{
    /// <summary>
    /// 行情与指标数据层，负责跨周期 K 线加载预热、价格口径映射、RSI/MACD/ATR 指标初始化与已收盘快照读取。
    /// </summary>
    internal sealed class IndicatorMarketDataFeed
    {
        private readonly Robot _robot;
        private readonly MacdRsiCrossSettings _settings;
        private readonly TimeFrame _resolvedMacdTimeFrame;
        private readonly Bars _macdBars;
        private readonly RelativeStrengthIndex _rsi;
        private readonly MacdCrossOver _macd;
        private readonly AverageTrueRange? _atr;

        /// <summary>
        /// 使用已完成初始化的 K 线序列与技术指标构建行情数据提供器。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="settings">当前生效的策略配置。</param>
        /// <param name="resolvedMacdTimeFrame">实际生效的 MACD 时间周期。</param>
        /// <param name="macdBars">MACD 对应的 K 线序列。</param>
        /// <param name="rsiAppliedPrice">RSI 计算价格口径。</param>
        /// <param name="macdAppliedPrice">MACD 计算价格口径。</param>
        /// <param name="rsi">已创建的 RSI 指标实例。</param>
        /// <param name="macd">已创建的 MACD 指标实例。</param>
        /// <param name="atr">已创建的 ATR 指标实例（未启用 ATR 保护时为 null）。</param>
        private IndicatorMarketDataFeed(
            Robot robot,
            MacdRsiCrossSettings settings,
            TimeFrame resolvedMacdTimeFrame,
            Bars macdBars,
            AppliedPriceMode rsiAppliedPrice,
            AppliedPriceMode macdAppliedPrice,
            RelativeStrengthIndex rsi,
            MacdCrossOver macd,
            AverageTrueRange? atr)
        {
            _robot = robot;
            _settings = settings;
            _resolvedMacdTimeFrame = resolvedMacdTimeFrame;
            _macdBars = macdBars;
            RsiAppliedPrice = rsiAppliedPrice;
            MacdAppliedPrice = macdAppliedPrice;
            _rsi = rsi;
            _macd = macd;
            _atr = atr;
        }

        /// <summary>
        /// 当前图表周期名称。
        /// </summary>
        public string ChartTimeFrameName => _robot.TimeFrame.Name;

        /// <summary>
        /// 实际生效的 MACD 时间周期名称。
        /// </summary>
        public string MacdTimeFrameName => _resolvedMacdTimeFrame.Name;

        /// <summary>
        /// RSI 计算使用的价格口径。
        /// </summary>
        public AppliedPriceMode RsiAppliedPrice { get; }

        /// <summary>
        /// MACD 计算使用的价格口径。
        /// </summary>
        public AppliedPriceMode MacdAppliedPrice { get; }

        /// <summary>
        /// 解析 MACD 周期、加载并预热历史 K 线序列并初始化 RSI/MACD/ATR 指标。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="settings">已通过校验的策略配置。</param>
        /// <param name="useCustomMacdTimeFrame">是否启用自定义 MACD 时间周期。</param>
        /// <param name="customMacdTimeFrame">用户配置的自定义 MACD 时间周期。</param>
        /// <param name="rsiAppliedPrice">RSI 计算价格口径。</param>
        /// <param name="macdAppliedPrice">MACD 计算价格口径。</param>
        /// <param name="feed">成功时输出初始化完成的行情数据提供器，否则为 null。</param>
        /// <param name="errorMessage">失败时输出具体错误说明，成功时为空字符串。</param>
        /// <returns>所有 K 线序列与指标初始化成功时返回 true，否则返回 false。</returns>
        public static bool TryCreate(
            Robot robot,
            MacdRsiCrossSettings settings,
            bool useCustomMacdTimeFrame,
            TimeFrame? customMacdTimeFrame,
            AppliedPriceMode rsiAppliedPrice,
            AppliedPriceMode macdAppliedPrice,
            out IndicatorMarketDataFeed? feed,
            out string errorMessage)
        {
            var resolvedMacdTimeFrame = ResolveMacdTimeFrame(robot.TimeFrame, useCustomMacdTimeFrame, customMacdTimeFrame);
            var macdBars = resolvedMacdTimeFrame == robot.TimeFrame
                ? robot.Bars
                : robot.MarketData.GetBars(resolvedMacdTimeFrame);

            if (macdBars == null)
            {
                feed = null;
                errorMessage = string.Format(
                    CultureInfo.InvariantCulture,
                    "无法加载 MACD 周期 {0} 的历史 K 线序列。",
                    resolvedMacdTimeFrame.Name);
                return false;
            }

            WarmupMacdBarsIfNeeded(robot.Bars, macdBars, settings);

            var rsiSource = SelectPriceSeries(robot.Bars, rsiAppliedPrice);
            var macdSource = SelectPriceSeries(macdBars, macdAppliedPrice);

            var rsi = robot.Indicators.RelativeStrengthIndex(rsiSource, settings.RsiPeriod);
            // 注意：cTrader MacdCrossOver 签名顺序为 (source, longCycle=慢线, shortCycle=快线, signalPeriods)
            var macd = robot.Indicators.MacdCrossOver(macdSource, settings.MacdSlowPeriod, settings.MacdFastPeriod, settings.MacdSignalPeriod);
            var atr = (settings.UseAtrStopLoss || settings.UseAtrTakeProfit)
                ? robot.Indicators.AverageTrueRange(robot.Bars, settings.AtrPeriod, MovingAverageType.Simple)
                : null;

            feed = new IndicatorMarketDataFeed(
                robot,
                settings,
                resolvedMacdTimeFrame,
                macdBars,
                rsiAppliedPrice,
                macdAppliedPrice,
                rsi,
                macd,
                atr);
            errorMessage = string.Empty;
            return true;
        }

        /// <summary>
        /// 读取图表周期最近一根已收盘 K 线（Last(1)）的 RSI 快照。
        /// </summary>
        /// <returns>数据完整时返回有效快照，否则返回不可用快照。</returns>
        public ClosedRsiBarSnapshot ReadClosedRsiSnapshot()
        {
            if (_robot.Bars.Count < 2 || _rsi.Result.Count < 2)
                return ClosedRsiBarSnapshot.Unavailable;

            var barOpenUtc = _robot.Bars.OpenTimes.Last(1);
            var rsiValue = _rsi.Result.Last(1);
            if (barOpenUtc == DateTime.MinValue || double.IsNaN(rsiValue) || double.IsInfinity(rsiValue))
                return ClosedRsiBarSnapshot.Unavailable;

            var barCloseUtc = TimeFrameDuration.CalculateBarCloseTimeUtc(barOpenUtc, _robot.TimeFrame.Name);
            return new ClosedRsiBarSnapshot(true, barOpenUtc, barCloseUtc, rsiValue);
        }

        /// <summary>
        /// 读取 MACD 应用周期最近两根已收盘 K 线（Last(1) 与 Last(2)）的主线与信号线快照。
        /// </summary>
        /// <returns>数据完整时返回有效快照，否则返回不可用快照。</returns>
        public ClosedMacdBarSnapshot ReadClosedMacdSnapshot()
        {
            if (_macdBars.Count < 3 || _macd.MACD.Count < 3 || _macd.Signal.Count < 3)
                return ClosedMacdBarSnapshot.Unavailable;

            var barOpenUtc = _macdBars.OpenTimes.Last(1);
            var mainCurrent = _macd.MACD.Last(1);
            var mainPrevious = _macd.MACD.Last(2);
            var signalCurrent = _macd.Signal.Last(1);
            var signalPrevious = _macd.Signal.Last(2);

            if (barOpenUtc == DateTime.MinValue ||
                double.IsNaN(mainCurrent) || double.IsInfinity(mainCurrent) ||
                double.IsNaN(mainPrevious) || double.IsInfinity(mainPrevious) ||
                double.IsNaN(signalCurrent) || double.IsInfinity(signalCurrent) ||
                double.IsNaN(signalPrevious) || double.IsInfinity(signalPrevious))
            {
                return ClosedMacdBarSnapshot.Unavailable;
            }

            var barCloseUtc = TimeFrameDuration.CalculateBarCloseTimeUtc(barOpenUtc, _resolvedMacdTimeFrame.Name);
            return new ClosedMacdBarSnapshot(
                true,
                barOpenUtc,
                barCloseUtc,
                mainCurrent,
                mainPrevious,
                signalCurrent,
                signalPrevious);
        }

        /// <summary>
        /// 读取图表周期上一根已收盘 K 线的 ATR 并换算为下单所需的相对止损/止盈 pip 距离。
        /// </summary>
        /// <param name="protection">输出计算得到的 ATR 保护参数。</param>
        /// <returns>计算成功时返回 true，数据未就绪或无效时返回 false。</returns>
        public bool TryCalculateAtrProtection(out AtrProtectionResult protection)
        {
            if (!_settings.UseAtrStopLoss && !_settings.UseAtrTakeProfit)
            {
                protection = new AtrProtectionResult(true, null, null);
                return true;
            }

            if (_atr == null || _atr.Result.Count < 2)
            {
                protection = AtrProtectionResult.Invalid;
                return false;
            }

            var atrValue = _atr.Result.Last(1);
            var spreadPrice = _robot.Symbol.Ask > _robot.Symbol.Bid
                ? _robot.Symbol.Ask - _robot.Symbol.Bid
                : 0.0;

            protection = ProtectionAndTrailingCalculator.CalculateAtrProtectionPips(
                _settings.UseAtrStopLoss,
                _settings.AtrStopMultiplier,
                _settings.UseAtrTakeProfit,
                _settings.AtrTakeProfitMultiplier,
                atrValue,
                spreadPrice,
                _robot.Symbol.TickSize,
                _robot.Symbol.PipSize);
            return protection.IsValid;
        }

        /// <summary>
        /// 解析 MACD 实际应用时间周期：未启用自定义周期或参数为空时回退至图表周期。
        /// </summary>
        /// <param name="chartTimeFrame">当前图表周期。</param>
        /// <param name="useCustomMacdTimeFrame">是否启用自定义 MACD 周期。</param>
        /// <param name="customMacdTimeFrame">配置的自定义 MACD 周期。</param>
        /// <returns>最终生效的 cTrader <see cref="TimeFrame"/>。</returns>
        private static TimeFrame ResolveMacdTimeFrame(
            TimeFrame chartTimeFrame,
            bool useCustomMacdTimeFrame,
            TimeFrame? customMacdTimeFrame)
        {
            if (!useCustomMacdTimeFrame || customMacdTimeFrame == null)
                return chartTimeFrame;

            return customMacdTimeFrame;
        }

        /// <summary>
        /// 当 MACD 使用独立时间周期且历史 K 线数量不足时，执行有上限的历史补拉以加速冷启动就绪。
        /// </summary>
        /// <param name="chartBars">当前图表 K 线序列。</param>
        /// <param name="macdBars">MACD 独立周期 K 线序列。</param>
        /// <param name="settings">当前策略配置。</param>
        private static void WarmupMacdBarsIfNeeded(Bars chartBars, Bars macdBars, MacdRsiCrossSettings settings)
        {
            if (macdBars == chartBars)
                return;

            var minimumBars = settings.MacdSlowPeriod + settings.MacdSignalPeriod + 5;
            for (var attempt = 0; attempt < 2 && macdBars.Count < minimumBars; attempt++)
            {
                var loaded = macdBars.LoadMoreHistory();
                if (loaded <= 0)
                    break;
            }
        }

        /// <summary>
        /// 根据价格口径枚举从 K 线序列中选择对应的数据序列。
        /// </summary>
        /// <param name="bars">目标时间周期的 K 线序列。</param>
        /// <param name="priceMode">指标计算价格口径。</param>
        /// <returns>对应的 <see cref="DataSeries"/> 价格序列。</returns>
        private static DataSeries SelectPriceSeries(Bars bars, AppliedPriceMode priceMode)
        {
            switch (priceMode)
            {
                case AppliedPriceMode.Open:
                    return bars.OpenPrices;
                case AppliedPriceMode.High:
                    return bars.HighPrices;
                case AppliedPriceMode.Low:
                    return bars.LowPrices;
                case AppliedPriceMode.Median:
                    return bars.MedianPrices;
                case AppliedPriceMode.Typical:
                    return bars.TypicalPrices;
                case AppliedPriceMode.Weighted:
                    return bars.WeightedPrices;
                default:
                    return bars.ClosePrices;
            }
        }
    }
}
