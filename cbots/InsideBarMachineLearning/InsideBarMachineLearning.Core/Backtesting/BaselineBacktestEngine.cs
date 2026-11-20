using System;
using System.Collections.Generic;
using InsideBarMachineLearning.Core.Baseline;
using InsideBarMachineLearning.Core.Domain;
using InsideBarMachineLearning.Core.Patterns;

namespace InsideBarMachineLearning.Core.Backtesting
{
    /// <summary>执行不含机器学习的 pattern-v1/risk-v1 OHLC 规则基线回测。</summary>
    public sealed class BaselineBacktestEngine
    {
        private readonly InsideBarDetector _detector;

        /// <summary>创建规则基线回测引擎。</summary>
        /// <param name="detector">严格孕线识别器。</param>
        public BaselineBacktestEngine(InsideBarDetector detector)
        {
            _detector = detector ?? throw new ArgumentNullException(nameof(detector));
        }

        /// <summary>按时间顺序运行规则基线回测。</summary>
        /// <param name="symbolName">品种名称。</param>
        /// <param name="timeFrameName">周期名称。</param>
        /// <param name="bars">包含历史点差的已收盘 K 线。</param>
        /// <param name="settings">冻结回测参数。</param>
        /// <returns>信号、拒绝和完成交易汇总。</returns>
        public BaselineBacktestResult Run(
            string symbolName,
            string timeFrameName,
            IReadOnlyList<BaselineBar> bars,
            BaselineBacktestSettings settings)
        {
            if (string.IsNullOrWhiteSpace(symbolName))
                throw new ArgumentException("Symbol is required.", nameof(symbolName));
            if (string.IsNullOrWhiteSpace(timeFrameName))
                throw new ArgumentException("Time frame is required.", nameof(timeFrameName));
            if (bars == null)
                throw new ArgumentNullException(nameof(bars));
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            ValidateSettings(settings);
            ValidateBars(bars);

            var result = new BaselineBacktestResult();
            var atrValues = WilderAtrCalculator.Calculate(bars, settings.AtrPeriod);
            var machine = new BaselineStateMachine(_detector);
            OpenTrade? openTrade = null;

            for (var index = 1; index < bars.Count; index++)
            {
                var bar = bars[index];
                InsideBarPattern? detectedPattern = null;
                if (_detector.TryDetect(symbolName, timeFrameName, bars[index - 1].Candle, bar.Candle, out detectedPattern))
                    result.RawPatternCount++;

                if (openTrade != null)
                {
                    var completed = TryExit(openTrade, bar.Candle, index, settings);
                    if (completed != null)
                    {
                        result.AddTrade(completed);
                        machine.MarkPositionClosed(index);
                        openTrade = null;
                    }

                    continue;
                }

                if (machine.State == BaselineState.Cooldown)
                {
                    machine.AdvanceCooldown(index);
                    if (machine.State != BaselineState.Idle)
                        continue;
                }

                if (machine.State == BaselineState.WaitingForBreakout)
                {
                    var decision = machine.EvaluateClosedBar(bar.Candle, index);
                    if (decision.Outcome == BreakoutOutcome.Ambiguous)
                    {
                        result.AmbiguousBreakoutCount++;
                        continue;
                    }

                    if (decision.Outcome == BreakoutOutcome.Expired)
                    {
                        result.ExpiredEventCount++;
                        continue;
                    }

                    if (decision.Outcome == BreakoutOutcome.Up || decision.Outcome == BreakoutOutcome.Down)
                    {
                        result.DirectionalBreakoutCount++;
                        var plan = CreateOpenTrade(machine.ActiveEvent!, decision.Outcome, bar, index, settings);
                        if (plan == null)
                        {
                            result.RejectedTradeCount++;
                            if (decision.SignalIdentity != null)
                                result.AddRejectedSignal(decision.SignalIdentity);
                            machine.RejectReadyTrade(index);
                            continue;
                        }

                        if (!machine.MarkPositionOpened(decision.Outcome))
                            throw new InvalidOperationException("State machine rejected a validated trade direction.");

                        openTrade = plan;
                        var sameBarExit = TryExit(openTrade, bar.Candle, index, settings);
                        if (sameBarExit != null)
                        {
                            result.AddTrade(sameBarExit);
                            machine.MarkPositionClosed(index);
                            openTrade = null;
                        }

                        continue;
                    }

                    continue;
                }

                if (machine.State != BaselineState.Idle || atrValues[index] == null || detectedPattern == null)
                    continue;

                result.PatternCount++;
                if (machine.TryArm(
                    detectedPattern,
                    atrValues[index]!.Value,
                    settings.BreakoutBufferAtr,
                    index,
                    settings.ValidBars))
                    result.AddEligibleSignal(detectedPattern.Identity);
            }

            if (openTrade != null && bars.Count > 0)
            {
                var lastBar = bars[bars.Count - 1].Candle;
                result.AddTrade(CreateCompletedTrade(openTrade, lastBar, lastBar.Close, "EndOfData", settings));
            }

            return result;
        }

        /// <summary>根据突破事件、成本和固定风险规则创建候选持仓。</summary>
        /// <param name="armedEvent">已经冻结边界的孕线事件。</param>
        /// <param name="direction">单向突破方向。</param>
        /// <param name="entryBar">突破 K 线及历史点差。</param>
        /// <param name="entryBarIndex">突破 K 线索引。</param>
        /// <param name="settings">冻结回测参数。</param>
        /// <returns>通过全部入场过滤时返回持仓，否则返回 null。</returns>
        private static OpenTrade? CreateOpenTrade(
            ArmedInsideBarEvent armedEvent,
            BreakoutOutcome direction,
            BaselineBar entryBar,
            int entryBarIndex,
            BaselineBacktestSettings settings)
        {
            if (entryBar.SpreadPips < 0 || entryBar.SpreadPips > settings.MaxSpreadPips)
                return null;

            var atrBuffer = (armedEvent.UpperTriggerPrice - armedEvent.Pattern.MotherBar.High) /
                            settings.BreakoutBufferAtr * settings.StopBufferAtr;
            if (settings.BreakoutBufferAtr == 0)
                atrBuffer = 0;

            var entryPrice = direction == BreakoutOutcome.Up
                ? armedEvent.UpperTriggerPrice
                : armedEvent.LowerTriggerPrice;
            var stopPrice = direction == BreakoutOutcome.Up
                ? armedEvent.Pattern.MotherBar.Low - atrBuffer
                : armedEvent.Pattern.MotherBar.High + atrBuffer;
            var riskPrice = direction == BreakoutOutcome.Up
                ? entryPrice - stopPrice
                : stopPrice - entryPrice;
            var riskPips = riskPrice / settings.PipSize;
            if (riskPips <= 0)
                return null;

            var targetPrice = direction == BreakoutOutcome.Up
                ? entryPrice + riskPrice * settings.RewardRisk
                : entryPrice - riskPrice * settings.RewardRisk;
            var targetPips = riskPips * settings.RewardRisk;
            var totalCostPips = settings.FixedRoundTripCostPips + entryBar.SpreadPips;
            var netRewardPips = targetPips - totalCostPips;

            if (entryBar.SpreadPips > targetPips * settings.MaxSpreadOfTargetPercent / 100.0 ||
                netRewardPips / riskPips <= settings.MinimumNetRewardRisk)
                return null;

            return new OpenTrade(
                armedEvent.Pattern.Identity,
                direction,
                entryBar.Candle.OpenTimeUtc,
                entryBarIndex,
                entryPrice,
                stopPrice,
                targetPrice,
                riskPips,
                totalCostPips);
        }

        /// <summary>按止损优先、目标其次和时间退出顺序评估持仓。</summary>
        /// <param name="trade">当前持仓。</param>
        /// <param name="bar">当前已收盘 K 线。</param>
        /// <param name="barIndex">当前 K 线索引。</param>
        /// <param name="settings">冻结回测参数。</param>
        /// <returns>触发退出时返回完成交易，否则返回 null。</returns>
        private static BaselineTrade? TryExit(
            OpenTrade trade,
            CandleSnapshot bar,
            int barIndex,
            BaselineBacktestSettings settings)
        {
            var stopTouched = trade.Direction == BreakoutOutcome.Up
                ? bar.Low <= trade.StopPrice
                : bar.High >= trade.StopPrice;
            if (stopTouched)
                return CreateCompletedTrade(trade, bar, trade.StopPrice, "StopLoss", settings);

            var targetTouched = trade.Direction == BreakoutOutcome.Up
                ? bar.High >= trade.TargetPrice
                : bar.Low <= trade.TargetPrice;
            if (targetTouched)
                return CreateCompletedTrade(trade, bar, trade.TargetPrice, "TakeProfit", settings);

            if (barIndex - trade.EntryBarIndex >= settings.MaxHoldingBars)
                return CreateCompletedTrade(trade, bar, bar.Close, "TimeExit", settings);

            return null;
        }

        /// <summary>根据退出价格计算扣除成本后的 pip 和 R。</summary>
        /// <param name="trade">当前持仓。</param>
        /// <param name="exitBar">退出 K 线。</param>
        /// <param name="exitPrice">退出价格。</param>
        /// <param name="reason">退出原因。</param>
        /// <param name="settings">冻结回测参数。</param>
        /// <returns>已完成规则基线交易。</returns>
        private static BaselineTrade CreateCompletedTrade(
            OpenTrade trade,
            CandleSnapshot exitBar,
            double exitPrice,
            string reason,
            BaselineBacktestSettings settings)
        {
            var grossPips = trade.Direction == BreakoutOutcome.Up
                ? (exitPrice - trade.EntryPrice) / settings.PipSize
                : (trade.EntryPrice - exitPrice) / settings.PipSize;
            var netPips = grossPips - trade.TotalCostPips;

            return new BaselineTrade(
                trade.SignalIdentity,
                trade.Direction,
                trade.EntryTimeUtc,
                exitBar.OpenTimeUtc,
                trade.EntryPrice,
                trade.StopPrice,
                trade.TargetPrice,
                exitPrice,
                netPips,
                netPips / trade.RiskPips,
                reason);
        }

        /// <summary>验证回测参数处于可计算范围。</summary>
        /// <param name="settings">待验证设置。</param>
        private static void ValidateSettings(BaselineBacktestSettings settings)
        {
            if (settings.PipSize <= 0 || settings.AtrPeriod < 1 ||
                settings.BreakoutBufferAtr <= 0 || settings.StopBufferAtr < 0 ||
                settings.ValidBars < 1 || settings.RewardRisk <= 0 ||
                settings.MaxHoldingBars < 1 || settings.FixedRoundTripCostPips < 0 ||
                settings.MaxSpreadPips <= 0 || settings.MaxSpreadOfTargetPercent <= 0 ||
                settings.MinimumNetRewardRisk <= 0)
                throw new ArgumentOutOfRangeException(nameof(settings), "Backtest settings contain invalid values.");
        }

        /// <summary>验证回测 K 线按时间升序且价格和点差有效。</summary>
        /// <param name="bars">待验证 K 线。</param>
        private void ValidateBars(IReadOnlyList<BaselineBar> bars)
        {
            for (var index = 0; index < bars.Count; index++)
            {
                if (bars[index] == null || !_detector.IsValidClosedCandle(bars[index].Candle) ||
                    double.IsNaN(bars[index].SpreadPips) || double.IsInfinity(bars[index].SpreadPips) ||
                    bars[index].SpreadPips < 0)
                    throw new ArgumentException("Backtest bars contain invalid values.", nameof(bars));

                if (index > 0 && bars[index].Candle.OpenTimeUtc <= bars[index - 1].Candle.OpenTimeUtc)
                    throw new ArgumentException("Backtest bars must be strictly ordered by UTC time.", nameof(bars));
            }
        }

        /// <summary>保存回测运行中的活动持仓状态。</summary>
        private sealed class OpenTrade
        {
            /// <summary>创建活动回测持仓。</summary>
            /// <param name="signalIdentity">来源事件标识。</param>
            /// <param name="direction">交易方向。</param>
            /// <param name="entryTimeUtc">入场 UTC 时间。</param>
            /// <param name="entryBarIndex">入场 K 线索引。</param>
            /// <param name="entryPrice">入场价格。</param>
            /// <param name="stopPrice">止损价格。</param>
            /// <param name="targetPrice">目标价格。</param>
            /// <param name="riskPips">毛风险 pip。</param>
            /// <param name="totalCostPips">点差、佣金和滑点总成本。</param>
            public OpenTrade(
                string signalIdentity,
                BreakoutOutcome direction,
                DateTime entryTimeUtc,
                int entryBarIndex,
                double entryPrice,
                double stopPrice,
                double targetPrice,
                double riskPips,
                double totalCostPips)
            {
                SignalIdentity = signalIdentity;
                Direction = direction;
                EntryTimeUtc = entryTimeUtc;
                EntryBarIndex = entryBarIndex;
                EntryPrice = entryPrice;
                StopPrice = stopPrice;
                TargetPrice = targetPrice;
                RiskPips = riskPips;
                TotalCostPips = totalCostPips;
            }

            /// <summary>来源事件标识。</summary>
            public string SignalIdentity { get; }

            /// <summary>交易方向。</summary>
            public BreakoutOutcome Direction { get; }

            /// <summary>入场 UTC 时间。</summary>
            public DateTime EntryTimeUtc { get; }

            /// <summary>入场 K 线索引。</summary>
            public int EntryBarIndex { get; }

            /// <summary>入场价格。</summary>
            public double EntryPrice { get; }

            /// <summary>止损价格。</summary>
            public double StopPrice { get; }

            /// <summary>目标价格。</summary>
            public double TargetPrice { get; }

            /// <summary>毛风险，单位为 pip。</summary>
            public double RiskPips { get; }

            /// <summary>点差、佣金和滑点总成本。</summary>
            public double TotalCostPips { get; }
        }
    }
}
