using System;
using cAlgo.API;
using cAlgo.Robots.GoldAsianBreakout.Execution;
using cAlgo.Robots.GoldAsianBreakout.Logging;
using cAlgo.Robots.GoldAsianBreakout.MarketData;
using cAlgo.Robots.GoldAsianBreakout.Risk;
using GoldAsianBreakoutBot.Core;

namespace cAlgo.Robots
{
    /// <summary>
    /// 黄金（XAUUSD）亚盘箱体突破与 1H ATR 波动率门控日内短线 cBot。
    /// 默认推荐运行周期为 Minute15 (M15)，严格在已收盘 K 线上评估信号与风控。
    /// 不使用马丁、网格或无限加仓，每笔订单必须附带止损并受唯一 Label 隔离保护。
    /// </summary>
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public sealed partial class GoldAsianBreakoutBot : Robot
    {
        private GoldAsianBreakoutSettings? _settings;
        private StrategyLogger? _logger;
        private MultiTimeFrameBarFeed? _barFeed;
        private GoldAsianBreakoutEngine? _engine;
        private OrderRiskGate? _riskGate;
        private OrderExecutionService? _executionService;

        /// <summary>
        /// 校验配置参数、预热历史行情、恢复当日箱体与风控基线并订阅平仓事件。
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

            if (!MultiTimeFrameBarFeed.TryCreate(this, _settings, out _barFeed, out var initError))
            {
                _logger.LogInitializationAborted(initError);
                Stop();
                return;
            }

            _engine = new GoldAsianBreakoutEngine(_settings);
            _riskGate = new OrderRiskGate(this, _settings);
            _executionService = new OrderExecutionService(this, _settings, _engine, _riskGate, _logger);

            _barFeed!.WarmupCurrentUtcDayBox(_engine);
            var nowUtc = Server.TimeInUtc.Kind == DateTimeKind.Utc
                ? Server.TimeInUtc
                : DateTime.SpecifyKind(Server.TimeInUtc, DateTimeKind.Utc);
            var existingTradesToday = _riskGate.InitializeDailyState(nowUtc);
            _engine.SyncTradesToday(nowUtc, existingTradesToday);

            Positions.Closed += OnPositionClosed;
            _logger.LogStarted(SymbolName, TimeFrame.Name, _settings);
        }

        /// <summary>
        /// 在每根图表 K 线收盘时推进亚盘箱体、1H 波动率门控和突破/强平决策。
        /// </summary>
        protected override void OnBarClosed()
        {
            if (_barFeed == null || _engine == null || _executionService == null)
                return;

            if (!_barFeed.TryGetLatestClosedSnapshot(out var closedBar, out var hasValidH1Atr, out var h1AtrBps))
                return;

            var hasOpen = _executionService.HasOpenStrategyPosition();
            var decision = _engine.EvaluateClosedBar(closedBar, hasValidH1Atr, h1AtrBps, hasOpen);
            _executionService.ExecuteDecision(decision);
        }

        /// <summary>
        /// 接收平台交易错误回调并触发日志与保护锁检查。
        /// </summary>
        /// <param name="error">cTrader 返回的交易错误对象。</param>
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
        /// 在实例停止时注销事件订阅并输出停止日志。
        /// </summary>
        protected override void OnStop()
        {
            Positions.Closed -= OnPositionClosed;
            (_logger ?? new StrategyLogger(WriteLog)).LogStopped("实例已安全停止（不自动强平存量持仓）。");
        }

        /// <summary>
        /// 监听本策略持仓平仓事件以实时更新当日亏损与连续亏损计数。
        /// </summary>
        /// <param name="args">cTrader 持仓平仓事件参数。</param>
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

            // 使用 History 查找对应平仓成交以获取精确 NetProfit（含佣金与隔夜费）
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
        /// 安全打印日志文本到 cTrader 日志面板。
        /// </summary>
        /// <param name="message">格式化后的完整日志字符串。</param>
        private void WriteLog(string message)
        {
            Print("{0}", message);
        }
    }
}
