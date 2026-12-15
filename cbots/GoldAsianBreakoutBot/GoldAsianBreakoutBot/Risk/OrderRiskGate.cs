using System;
using System.Globalization;
using cAlgo.API;
using GoldAsianBreakoutBot.Core;

namespace cAlgo.Robots.GoldAsianBreakout.Risk
{
    /// <summary>
    /// 通过前置风控校验后生成的下单参数包。
    /// </summary>
    internal readonly struct ApprovedOrderPlan
    {
        /// <summary>
        /// 初始化合规下单参数包。
        /// </summary>
        /// <param name="tradeType">下单方向。</param>
        /// <param name="volumeInUnits">标准化后的合法交易量（Units）。</param>
        /// <param name="stopLossPips">初始止损距离（pip）。</param>
        /// <param name="takeProfitPips">初始止盈距离（pip）。</param>
        /// <param name="stopLossPrice">拟设置的绝对止损价格。</param>
        /// <param name="takeProfitPrice">拟设置的绝对止盈价格。</param>
        public ApprovedOrderPlan(
            TradeType tradeType,
            double volumeInUnits,
            double stopLossPips,
            double takeProfitPips,
            double stopLossPrice,
            double takeProfitPrice)
        {
            TradeType = tradeType;
            VolumeInUnits = volumeInUnits;
            StopLossPips = stopLossPips;
            TakeProfitPips = takeProfitPips;
            StopLossPrice = stopLossPrice;
            TakeProfitPrice = takeProfitPrice;
        }

        /// <summary>下单方向。</summary>
        public TradeType TradeType { get; }

        /// <summary>标准化交易量（Units）。</summary>
        public double VolumeInUnits { get; }

        /// <summary>止损距离（pip）。</summary>
        public double StopLossPips { get; }

        /// <summary>止盈距离（pip）。</summary>
        public double TakeProfitPips { get; }

        /// <summary>绝对止损参考价。</summary>
        public double StopLossPrice { get; }

        /// <summary>绝对止盈参考价。</summary>
        public double TakeProfitPrice { get; }
    }

    /// <summary>
    /// 开仓前置风控门禁层，负责点差过滤、仓位隔离上限、保证金保护、日内亏损熔断、连续亏损保护与以损定仓计算。
    /// </summary>
    internal sealed class OrderRiskGate
    {
        private readonly Robot _robot;
        private readonly GoldAsianBreakoutSettings _settings;

        private DateTime _currentRiskDayUtc = DateTime.MinValue;
        private double _dayStartEquity;
        private double _realizedNetToday;
        private int _consecutiveLosses;

        /// <summary>
        /// 初始化风控门禁服务。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="settings">策略配置。</param>
        public OrderRiskGate(Robot robot, GoldAsianBreakoutSettings settings)
        {
            _robot = robot ?? throw new ArgumentNullException(nameof(robot));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>
        /// 启动时基于本策略历史成交与持仓恢复当日已实现盈亏、连续亏损计数及当日已开仓数。
        /// </summary>
        /// <param name="nowUtc">当前 UTC 时间。</param>
        /// <returns>今日已执行的本策略开仓笔数。</returns>
        public int InitializeDailyState(DateTime nowUtc)
        {
            var todayUtc = nowUtc.Date;
            _currentRiskDayUtc = todayUtc;
            _dayStartEquity = Math.Max(0.0, _robot.Account.Equity);
            _realizedNetToday = 0.0;
            _consecutiveLosses = 0;

            var tradesOpenedToday = 0;
            foreach (var pos in _robot.Positions.FindAll(_settings.Label, _robot.SymbolName))
            {
                if (ToUtc(pos.EntryTime).Date == todayUtc)
                    tradesOpenedToday++;
            }

            foreach (var hist in _robot.History)
            {
                if (!string.Equals(hist.Label, _settings.Label, StringComparison.Ordinal) ||
                    !string.Equals(hist.SymbolName, _robot.SymbolName, StringComparison.Ordinal))
                {
                    continue;
                }

                if (ToUtc(hist.EntryTime).Date == todayUtc)
                    tradesOpenedToday++;

                if (ToUtc(hist.ClosingTime).Date == todayUtc)
                {
                    _realizedNetToday += hist.NetProfit;
                    _consecutiveLosses = hist.NetProfit < 0.0 ? _consecutiveLosses + 1 : 0;
                }
            }

            return tradesOpenedToday;
        }

        /// <summary>
        /// 在有本策略仓位平仓时更新当日净盈亏与连续亏损计数。
        /// </summary>
        /// <param name="closedPosition">已平仓的策略持仓。</param>
        /// <param name="closeTimeUtc">平仓 UTC 时间。</param>
        public void OnStrategyPositionClosed(HistoricalTrade closedPosition, DateTime closeTimeUtc)
        {
            EnsureRiskDay(closeTimeUtc.Date);
            _realizedNetToday += closedPosition.NetProfit;
            _consecutiveLosses = closedPosition.NetProfit < 0.0 ? _consecutiveLosses + 1 : 0;
        }

        /// <summary>
        /// 逐项检查开仓风控条件并计算标准化交易量与保护价格。
        /// </summary>
        /// <param name="decision">状态机生成的开仓决策。</param>
        /// <param name="isExecutionLocked">执行器是否处于错误保护锁定状态。</param>
        /// <param name="plan">通过时输出合规下单参数包。</param>
        /// <param name="rejectReason">拒绝时输出具体风控原因。</param>
        /// <returns>全部风控检查通过时返回 true，否则返回 false。</returns>
        public bool TryPrepareOrder(
            EngineDecision decision,
            bool isExecutionLocked,
            out ApprovedOrderPlan plan,
            out string rejectReason)
        {
            plan = default;
            EnsureRiskDay(decision.SignalBarOpenTimeUtc.Date);

            if (!_settings.EnableTrading)
            {
                rejectReason = "交易开关 EnableTrading 已关闭（仅记录信号）。";
                return false;
            }

            if (isExecutionLocked)
            {
                rejectReason = "交易执行保护锁已激活，停止新开仓。";
                return false;
            }

            var ownPositions = _robot.Positions.FindAll(_settings.Label, _robot.SymbolName);
            if (ownPositions.Length >= _settings.MaxPositions)
            {
                rejectReason = string.Format(
                    CultureInfo.InvariantCulture,
                    "当前策略持仓数 {0} 已达上限 {1}。",
                    ownPositions.Length,
                    _settings.MaxPositions);
                return false;
            }

            var maxAllowedDailyLoss = _dayStartEquity * _settings.DailyMaxLossPercent / 100.0;
            if (_realizedNetToday <= -maxAllowedDailyLoss)
            {
                rejectReason = string.Format(
                    CultureInfo.InvariantCulture,
                    "当日已实现亏损 {0:F2} 触发日内最大亏损熔断 (-{1:F2})。",
                    _realizedNetToday,
                    maxAllowedDailyLoss);
                return false;
            }

            if (_consecutiveLosses >= _settings.MaxConsecutiveLosses)
            {
                rejectReason = string.Format(
                    CultureInfo.InvariantCulture,
                    "连续亏损 {0} 笔达到上限 {1}，停止新开仓。",
                    _consecutiveLosses,
                    _settings.MaxConsecutiveLosses);
                return false;
            }

            var bid = _robot.Symbol.Bid;
            var ask = _robot.Symbol.Ask;
            var pipSize = _robot.Symbol.PipSize;
            if (bid <= 0.0 || ask <= 0.0 || pipSize <= 0.0)
            {
                rejectReason = "当前报价或 PipSize 无效。";
                return false;
            }

            var spreadPips = (ask - bid) / pipSize;
            if (spreadPips > _settings.MaxSpreadPips)
            {
                rejectReason = string.Format(
                    CultureInfo.InvariantCulture,
                    "实时点差 {0:F2} pip 超过上限 {1:F2} pip。",
                    spreadPips,
                    _settings.MaxSpreadPips);
                return false;
            }

            var tradeType = decision.Action == EngineActionType.OpenLong ? TradeType.Buy : TradeType.Sell;
            var entryEstimate = tradeType == TradeType.Buy ? ask : bid;

            var stopLossPips = decision.StopLossDistancePrice / pipSize;
            var takeProfitPips = decision.TakeProfitDistancePrice / pipSize;
            if (stopLossPips <= 0.0 || takeProfitPips <= 0.0)
            {
                rejectReason = "计算得到的止损或止盈 pip 距离无效。";
                return false;
            }

            var riskAmount = _robot.Account.Equity * _settings.RiskPerTradePercent / 100.0;
            var volume = _robot.Symbol.VolumeForFixedRisk(riskAmount, stopLossPips, RoundingMode.Down);
            volume = _robot.Symbol.NormalizeVolumeInUnits(volume, RoundingMode.Down);

            if (volume < _robot.Symbol.VolumeInUnitsMin || volume <= 0.0)
            {
                rejectReason = string.Format(
                    CultureInfo.InvariantCulture,
                    "以损定仓计算的交易量低于最小手数要求（MinUnits={0}）。",
                    _robot.Symbol.VolumeInUnitsMin);
                return false;
            }

            volume = Math.Min(volume, _robot.Symbol.VolumeInUnitsMax);

            var actualRisk = _robot.Symbol.AmountRisked(volume, stopLossPips);
            if (actualRisk > riskAmount * 1.10 + 0.05)
            {
                rejectReason = string.Format(
                    CultureInfo.InvariantCulture,
                    "标准化手数后风险金额 {0:F2} 超出设定上限 {1:F2}。",
                    actualRisk,
                    riskAmount);
                return false;
            }

            if (_robot.Account.Margin > 0.0 &&
                _robot.Account.MarginLevel.HasValue &&
                _robot.Account.MarginLevel.Value < _settings.MinMarginLevelPercent)
            {
                rejectReason = string.Format(
                    CultureInfo.InvariantCulture,
                    "账户保证金水平 {0:F1}% 低于最低门槛 {1:F1}%。",
                    _robot.Account.MarginLevel.Value,
                    _settings.MinMarginLevelPercent);
                return false;
            }

            var digits = _robot.Symbol.Digits;
            var slPrice = tradeType == TradeType.Buy
                ? Math.Round(entryEstimate - decision.StopLossDistancePrice, digits)
                : Math.Round(entryEstimate + decision.StopLossDistancePrice, digits);
            var tpPrice = tradeType == TradeType.Buy
                ? Math.Round(entryEstimate + decision.TakeProfitDistancePrice, digits)
                : Math.Round(entryEstimate - decision.TakeProfitDistancePrice, digits);

            plan = new ApprovedOrderPlan(
                tradeType,
                volume,
                stopLossPips,
                takeProfitPips,
                slPrice,
                tpPrice);
            rejectReason = string.Empty;
            return true;
        }

        /// <summary>
        /// 切换 UTC 自然日时重置日内风控基准与连亏状态。
        /// </summary>
        /// <param name="utcDate">当前 UTC 日期。</param>
        private void EnsureRiskDay(DateTime utcDate)
        {
            if (_currentRiskDayUtc == utcDate)
                return;

            _currentRiskDayUtc = utcDate;
            _dayStartEquity = Math.Max(0.0, _robot.Account.Equity);
            _realizedNetToday = 0.0;
            _consecutiveLosses = 0;
        }

        /// <summary>
        /// 将平台时间统一标记为 UTC Kind。
        /// </summary>
        /// <param name="dt">输入时间。</param>
        /// <returns>UTC 时间。</returns>
        private static DateTime ToUtc(DateTime dt)
        {
            return dt.Kind == DateTimeKind.Utc
                ? dt
                : DateTime.SpecifyKind(dt, DateTimeKind.Utc);
        }
    }
}
