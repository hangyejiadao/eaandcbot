using System;
using System.Globalization;
using cAlgo.API;
using GoldAsiaMomentumBot.Core;

namespace cAlgo.Robots.GoldAsiaMomentum.Risk
{
    /// <summary>
    /// 通过风控门禁审批后的标准化下单计划。
    /// </summary>
    internal readonly struct ApprovedMomentumOrder
    {
        /// <summary>
        /// 初始化合规下单计划。
        /// </summary>
        /// <param name="tradeType">下单方向。</param>
        /// <param name="volumeInUnits">标准化仓位（Units）。</param>
        /// <param name="stopLossPips">止损距离（pip）。</param>
        /// <param name="takeProfitPips">止盈距离（pip）。</param>
        public ApprovedMomentumOrder(
            TradeType tradeType,
            double volumeInUnits,
            double stopLossPips,
            double takeProfitPips)
        {
            TradeType = tradeType;
            VolumeInUnits = volumeInUnits;
            StopLossPips = stopLossPips;
            TakeProfitPips = takeProfitPips;
        }

        /// <summary>交易方向。</summary>
        public TradeType TradeType { get; }

        /// <summary>仓位数量（Units）。</summary>
        public double VolumeInUnits { get; }

        /// <summary>止损距离（pip）。</summary>
        public double StopLossPips { get; }

        /// <summary>止盈距离（pip）。</summary>
        public double TakeProfitPips { get; }
    }

    /// <summary>
    /// 亚盘动量延续前置风控门禁：负责点差过滤、仓位上限、单日亏损熔断、连亏停盘、保证金水平校验与固定风险以损定仓。
    /// </summary>
    internal sealed class OrderRiskGate
    {
        private readonly Robot _robot;
        private readonly GoldAsiaMomentumSettings _settings;

        private DateTime _currentRiskDayUtc = DateTime.MinValue;
        private double _dayStartEquity;
        private double _realizedNetToday;
        private int _consecutiveLosses;

        /// <summary>
        /// 初始化前置风控门禁服务。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="settings">策略配置。</param>
        public OrderRiskGate(Robot robot, GoldAsiaMomentumSettings settings)
        {
            _robot = robot ?? throw new ArgumentNullException(nameof(robot));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>
        /// 启动时从历史成交重建当日净盈亏基线与连续亏损计数器。
        /// </summary>
        /// <param name="nowUtc">当前 UTC 时间。</param>
        public void InitializeDailyState(DateTime nowUtc)
        {
            var today = nowUtc.Date;
            _currentRiskDayUtc = today;
            _dayStartEquity = Math.Max(0.0, _robot.Account.Equity);
            _realizedNetToday = 0.0;
            _consecutiveLosses = 0;

            foreach (var hist in _robot.History)
            {
                if (!string.Equals(hist.Label, _settings.Label, StringComparison.Ordinal) ||
                    !string.Equals(hist.SymbolName, _robot.SymbolName, StringComparison.Ordinal))
                {
                    continue;
                }

                if (ToUtc(hist.ClosingTime).Date == today)
                {
                    _realizedNetToday += hist.NetProfit;
                    _consecutiveLosses = hist.NetProfit < 0.0 ? _consecutiveLosses + 1 : 0;
                }
            }
        }

        /// <summary>
        /// 当本策略仓位平仓时累计当日已实现盈亏并更新连续亏损次数。
        /// </summary>
        /// <param name="trade">已平仓历史成交记录。</param>
        /// <param name="closeTimeUtc">平仓 UTC 时间。</param>
        public void OnStrategyPositionClosed(HistoricalTrade trade, DateTime closeTimeUtc)
        {
            EnsureRiskDay(closeTimeUtc.Date);
            _realizedNetToday += trade.NetProfit;
            _consecutiveLosses = trade.NetProfit < 0.0 ? _consecutiveLosses + 1 : 0;
        }

        /// <summary>
        /// 校验全部交易安全条件并基于实时账户净值与止损距离计算下单数量。
        /// </summary>
        /// <param name="decision">状态机开仓决策。</param>
        /// <param name="isExecutionLocked">执行异常锁是否处于激活状态。</param>
        /// <param name="order">通过校验时输出合规下单计划。</param>
        /// <param name="rejectReason">拒绝时输出明确原因。</param>
        /// <returns>全部通过返回 true。</returns>
        public bool TryPrepareOrder(
            MomentumDecision decision,
            bool isExecutionLocked,
            out ApprovedMomentumOrder order,
            out string rejectReason)
        {
            order = default;
            EnsureRiskDay(decision.SignalBarOpenTimeUtc.Date);

            if (!_settings.EnableTrading)
            {
                rejectReason = "EnableTrading 已关闭（仅记录信号）。";
                return false;
            }

            if (isExecutionLocked)
            {
                rejectReason = "执行保护锁已激活。";
                return false;
            }

            var ownPositions = _robot.Positions.FindAll(_settings.Label, _robot.SymbolName);
            if (ownPositions.Length >= _settings.MaxPositions)
            {
                rejectReason = "当前策略持仓数量已达上限。";
                return false;
            }

            var maxDailyLoss = _dayStartEquity * _settings.DailyMaxLossPercent / 100.0;
            if (_realizedNetToday <= -maxDailyLoss)
            {
                rejectReason = string.Format(
                    CultureInfo.InvariantCulture,
                    "触发单日亏损熔断 ({0:F2} <= -{1:F2})。",
                    _realizedNetToday,
                    maxDailyLoss);
                return false;
            }

            if (_consecutiveLosses >= _settings.MaxConsecutiveLosses)
            {
                rejectReason = string.Format(
                    CultureInfo.InvariantCulture,
                    "达到当日最大连续亏损次数 {0}。",
                    _consecutiveLosses);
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
                    "当前实时点差 {0:F2} pip 超过上限 {1:F2} pip。",
                    spreadPips,
                    _settings.MaxSpreadPips);
                return false;
            }

            var stopPips = decision.StopLossDistancePrice / pipSize;
            var tpPips = decision.TakeProfitDistancePrice / pipSize;
            if (stopPips <= 0.0 || tpPips <= 0.0)
            {
                rejectReason = "止损或止盈 pip 距离无效。";
                return false;
            }

            var riskAmount = _robot.Account.Equity * _settings.RiskPerTradePercent / 100.0;
            var volume = _robot.Symbol.VolumeForFixedRisk(riskAmount, stopPips, RoundingMode.Down);
            volume = _robot.Symbol.NormalizeVolumeInUnits(volume, RoundingMode.Down);
            if (volume < _robot.Symbol.VolumeInUnitsMin || volume <= 0.0)
            {
                rejectReason = "按止损计算的手数低于最小允许交易量。";
                return false;
            }

            volume = Math.Min(volume, _robot.Symbol.VolumeInUnitsMax);
            var actualRisk = _robot.Symbol.AmountRisked(volume, stopPips);
            if (actualRisk > riskAmount * 1.10 + 0.05)
            {
                rejectReason = "标准化后实际风险金额超出设定容差范围。";
                return false;
            }

            if (_robot.Account.Margin > 0.0 &&
                _robot.Account.MarginLevel.HasValue &&
                _robot.Account.MarginLevel.Value < _settings.MinMarginLevelPercent)
            {
                rejectReason = "账户保证金水平低于最低安全要求。";
                return false;
            }

            var tradeType = decision.Action == MomentumActionType.OpenLong ? TradeType.Buy : TradeType.Sell;
            order = new ApprovedMomentumOrder(tradeType, volume, stopPips, tpPips);
            rejectReason = string.Empty;
            return true;
        }

        /// <summary>
        /// 切换 UTC 新交易日时重置日初权益与连亏状态。
        /// </summary>
        /// <param name="utcDate">当前 UTC 日期。</param>
        private void EnsureRiskDay(DateTime utcDate)
        {
            if (_currentRiskDayUtc == utcDate) return;
            _currentRiskDayUtc = utcDate;
            _dayStartEquity = Math.Max(0.0, _robot.Account.Equity);
            _realizedNetToday = 0.0;
            _consecutiveLosses = 0;
        }

        /// <summary>
        /// 将时间转换为 UTC DateTime。
        /// </summary>
        /// <param name="dt">输入时间。</param>
        /// <returns>UTC 时间。</returns>
        private static DateTime ToUtc(DateTime dt)
        {
            return dt.Kind == DateTimeKind.Utc ? dt : DateTime.SpecifyKind(dt, DateTimeKind.Utc);
        }
    }
}
