using System;
using cAlgo.API;
using cAlgo.Robots.GoldTrendRsiScalper.Execution;
using cAlgo.Robots.GoldTrendRsiScalper.Logging;
using cAlgo.Robots.GoldTrendRsiScalper.MarketData;
using cAlgo.Robots.GoldTrendRsiScalper.Risk;
using GoldTrendRsiScalperBot.Core;

namespace cAlgo.Robots
{
    /// <summary>
    /// 黄金（XAUUSD）M5 顺 H1 趋势回调 RSI(5) 短线剥头皮 cBot。
    /// 默认推荐运行周期为 Minute5 (M5)，持仓上限 6 根 M5（30 分钟时间止损）。
    /// 不使用马丁、网格或加仓，所有开仓与时间止损严格基于已收盘 K 线并受唯一 Label 隔离。
    /// </summary>
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public sealed partial class GoldTrendRsiScalperBot : Robot
    {
        private GoldTrendRsiScalperSettings? _settings;
        private StrategyLogger? _logger;
        private MultiTimeFrameScalpFeed? _feed;
        private GoldTrendRsiScalperEngine? _engine;
        private OrderRiskGate? _riskGate;
        private OrderExecutionService? _executionService;

        /// <summary>
        /// 校验参数、预热 M5/H1 历史 K 线、恢复日内风控状态并同步存量持仓时间止损进度。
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

            if (!MultiTimeFrameScalpFeed.TryCreate(this, _settings, out _feed, out var initError))
            {
                _logger.LogInitializationAborted(initError);
                Stop();
                return;
            }

            _engine = new GoldTrendRsiScalperEngine(_settings);
            _riskGate = new OrderRiskGate(this, _settings);
            _executionService = new OrderExecutionService(this, _settings, _engine, _riskGate, _logger);

            var nowUtc = Server.TimeInUtc.Kind == DateTimeKind.Utc
                ? Server.TimeInUtc
                : DateTime.SpecifyKind(Server.TimeInUtc, DateTimeKind.Utc);
            _riskGate.InitializeDailyState(nowUtc);

            if (_executionService.TryGetOpenPositionEntryTimeUtc(out var entryUtc))
            {
                var barsHeld = _feed!.CountClosedBarsSince(entryUtc);
                _engine.SyncOpenPositionState(true, barsHeld);
            }

            Positions.Closed += OnPositionClosed;
            _logger.LogStarted(SymbolName, TimeFrame.Name, _settings);
        }

        /// <summary>
        /// 在每根 M5 K 线收盘时推进状态机并执行剥头皮开仓或时间止损平仓。
        /// </summary>
        protected override void OnBarClosed()
        {
            if (_feed == null || _engine == null || _executionService == null)
                return;

            if (!_feed.TryGetLatestClosedSnapshot(
                    out var closedBar,
                    out var hasRsi,
                    out var rsiValue,
                    out var hasM5Atr,
                    out var m5AtrPrice,
                    out var hasH1Regime,
                    out var h1Dir,
                    out var h1AtrBps))
            {
                return;
            }

            var hasOpen = _executionService.HasOpenStrategyPosition();
            var decision = _engine.EvaluateClosedBar(
                closedBar,
                hasRsi,
                rsiValue,
                hasM5Atr,
                m5AtrPrice,
                hasH1Regime,
                h1Dir,
                h1AtrBps,
                hasOpen);

            _executionService.ExecuteDecision(decision);
        }

        /// <summary>
        /// 记录交易平台回调错误并在致命错误下激活保护锁。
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
        /// 实例停止时清理事件订阅并输出停机日志。
        /// </summary>
        protected override void OnStop()
        {
            Positions.Closed -= OnPositionClosed;
            (_logger ?? new StrategyLogger(WriteLog)).LogStopped("实例已安全停止（不自动强平存量持仓）。");
        }

        /// <summary>
        /// 监听本策略持仓平仓事件以更新当日盈亏与连亏计数。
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
        /// 将格式化日志输出至 cTrader 日志面板。
        /// </summary>
        /// <param name="message">日志内容。</param>
        private void WriteLog(string message)
        {
            Print("{0}", message);
        }
    }
}
