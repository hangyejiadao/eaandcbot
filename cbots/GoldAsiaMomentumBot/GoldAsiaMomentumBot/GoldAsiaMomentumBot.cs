using System;
using cAlgo.API;
using cAlgo.Robots.GoldAsiaMomentum.Execution;
using cAlgo.Robots.GoldAsiaMomentum.Logging;
using cAlgo.Robots.GoldAsiaMomentum.MarketData;
using cAlgo.Robots.GoldAsiaMomentum.Risk;
using GoldAsiaMomentumBot.Core;

namespace cAlgo.Robots
{
    /// <summary>
    /// 黄金（XAUUSD）M30 亚盘动量延续（00:00–07:00 UTC 净动量驱动 07:30 UTC 顺势入场）cBot。
    /// 默认推荐运行周期为 Minute30 (M30)，持仓于 16:30 UTC 或最晚 24 根 M30 自动了结。
    /// 不使用马丁、网格或逆势加仓，所有信号与风控严格基于已收盘 K 线并由唯一 Label 隔离管理。
    /// </summary>
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public sealed partial class GoldAsiaMomentumBot : Robot
    {
        private GoldAsiaMomentumSettings? _settings;
        private StrategyLogger? _logger;
        private MultiTimeFrameAsiaMomFeed? _feed;
        private GoldAsiaMomentumEngine? _engine;
        private OrderRiskGate? _riskGate;
        private OrderExecutionService? _executionService;

        /// <summary>
        /// 校验参数、预热 M30 与 H1 K 线、回溯当日早盘价格基线并恢复风控与持仓状态。
        /// </summary>
        protected override void OnStart()
        {
            _logger = new StrategyLogger(WriteLog);
            _settings = BuildSettings();

            if (!_settings.Validate(out var validationError))
            {
                _logger.LogInitializationAborted(validationError);
                Stop();
                return;
            }

            if (!MultiTimeFrameAsiaMomFeed.TryCreate(this, _settings, out _feed, out var initError))
            {
                _logger.LogInitializationAborted(initError);
                Stop();
                return;
            }

            _engine = new GoldAsiaMomentumEngine(_settings);
            _riskGate = new OrderRiskGate(this, _settings);
            _executionService = new OrderExecutionService(this, _settings, _engine, _riskGate, _logger);

            var nowUtc = Server.TimeInUtc.Kind == DateTimeKind.Utc
                ? Server.TimeInUtc
                : DateTime.SpecifyKind(Server.TimeInUtc, DateTimeKind.Utc);
            _riskGate.InitializeDailyState(nowUtc);

            _feed!.WarmupTodayClosedBars(_engine, nowUtc.Date);
            var hasTradedOrOpenToday = _executionService.TryGetOpenOrTodayTradedState(nowUtc.Date, out var hasOpenPos, out var openEntryUtc);
            var barsHeld = hasOpenPos ? _feed.CountClosedBarsSince(openEntryUtc) : 0;
            _engine.SyncRestoredDayState(hasTradedOrOpenToday, barsHeld);

            Positions.Closed += OnPositionClosed;
            _logger.LogStarted(SymbolName, TimeFrame.Name, _settings);
        }

        /// <summary>
        /// 在每根 M30 K 线收盘时推进亚盘动量状态机并执行开仓或尾盘/时间平仓。
        /// </summary>
        protected override void OnBarClosed()
        {
            if (_feed == null || _engine == null || _executionService == null)
                return;

            if (!_feed.TryGetLatestClosedSnapshot(
                    out var closedBar,
                    out var hasM30Atr,
                    out var m30AtrPrice,
                    out var hasH1Regime,
                    out var h1Dir,
                    out var h1AtrBps))
            {
                return;
            }

            var hasOpen = _executionService.HasOpenStrategyPosition();
            var decision = _engine.EvaluateClosedBar(
                closedBar,
                hasM30Atr,
                m30AtrPrice,
                hasH1Regime,
                h1Dir,
                h1AtrBps,
                hasOpen);

            _executionService.ExecuteDecision(decision);
        }

        /// <summary>
        /// 记录交易平台回调错误并在致命错误下激活执行锁定保护。
        /// </summary>
        /// <param name="error">cTrader 错误对象。</param>
        protected override void OnError(Error error)
        {
            if (_executionService == null)
            {
                (_logger ?? new StrategyLogger(WriteLog)).LogTradingError(error.Code);
                return;
            }

            _executionService.HandleTradingError(error);
        }

        /// <summary>
        /// 实例停止时解除事件绑定并记录停机信息（保留存量带止损仓位不强平）。
        /// </summary>
        protected override void OnStop()
        {
            Positions.Closed -= OnPositionClosed;
            (_logger ?? new StrategyLogger(WriteLog)).LogStopped("实例已安全停止（不自动强平存量持仓）。");
        }

        /// <summary>
        /// 监听本策略持仓平仓事件以更新日内实现盈亏与连续亏损保护计数。
        /// </summary>
        /// <param name="args">持仓平仓事件参数。</param>
        private void OnPositionClosed(PositionClosedEventArgs args)
        {
            if (_settings == null || _riskGate == null)
                return;

            var pos = args.Position;
            if (!string.Equals(pos.Label, _settings.Label, StringComparison.Ordinal) ||
                !string.Equals(pos.SymbolName, SymbolName, StringComparison.Ordinal))
            {
                return;
            }

            var closeUtc = Server.TimeInUtc.Kind == DateTimeKind.Utc
                ? Server.TimeInUtc
                : DateTime.SpecifyKind(Server.TimeInUtc, DateTimeKind.Utc);

            for (var i = History.Count - 1; i >= 0; i--)
            {
                var trade = History[i];
                if (trade.PositionId == pos.Id)
                {
                    _riskGate.OnStrategyPositionClosed(trade, closeUtc);
                    return;
                }
            }
        }

        /// <summary>
        /// 将格式化日志写入 cTrader 平台日志窗口。
        /// </summary>
        /// <param name="message">日志消息。</param>
        private void WriteLog(string message)
        {
            Print("{0}", message);
        }
    }
}
