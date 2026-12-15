using System;

namespace GoldAsiaMomentumBot.Core
{
    /// <summary>
    /// 黄金 M30 亚盘动量延续（GoldAsiaMomentumBot）无平台依赖确定性状态机。
    /// 每日跟踪 UTC 00:00 开盘价与亚洲时段（00:00–07:00 UTC）末收盘价的净收益率（bps），
    /// 在高 H1 波动率门控下于 07:30 UTC（07:00 M30 K 线收盘后）顺势入场，并按 16:00 UTC 尾盘强平或 24 根时间止损管理持仓。
    /// </summary>
    public sealed class GoldAsiaMomentumEngine
    {
        private readonly GoldAsiaMomentumSettings _settings;

        private DateTime _currentDateUtc = DateTime.MinValue;
        private double _dayOpenPrice = double.NaN;
        private double _asiaClosePrice = double.NaN;
        private bool _tradedToday;
        private int _barsHeld;

        /// <summary>
        /// 初始化核心状态机实例。
        /// </summary>
        /// <param name="settings">策略配置。</param>
        public GoldAsiaMomentumEngine(GoldAsiaMomentumSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            if (!_settings.Validate(out var err))
                throw new ArgumentException("无效策略参数: " + err, nameof(settings));
        }

        /// <summary>获取当日 UTC 00:00 参考开盘价。</summary>
        public double CurrentDayOpenPrice => _dayOpenPrice;

        /// <summary>获取当日观测到的最新亚盘收盘价。</summary>
        public double CurrentAsiaClosePrice => _asiaClosePrice;

        /// <summary>获取当日是否已经触发过交易（或启动回溯检测到已交易）。</summary>
        public bool HasTradedToday => _tradedToday;

        /// <summary>
        /// 在实盘重启恢复时同步当日状态（当已存在持仓或今日历史成交时标记当日已入场并恢复持仓根数）。
        /// </summary>
        /// <param name="hasOpenOrTodayHistoryTrade">若今日已有本策略持仓或今日已平仓成交则为 true。</param>
        /// <param name="barsHeldCount">当前持仓已持有的已收盘 K 线根数。</param>
        public void SyncRestoredDayState(bool hasOpenOrTodayHistoryTrade, int barsHeldCount)
        {
            if (hasOpenOrTodayHistoryTrade)
                _tradedToday = true;
            _barsHeld = Math.Max(0, barsHeldCount);
        }

        /// <summary>
        /// 在回测或实盘回放当日早盘历史 K 线时仅推进日内价格累积与已交易标记，不产生实盘下单。
        /// </summary>
        /// <param name="closedBar">当日已收盘历史 M30 K 线。</param>
        public void WarmupDayBar(ClosedBarSnapshot closedBar)
        {
            var barDate = closedBar.OpenTimeUtc.Date;
            if (barDate != _currentDateUtc)
                ResetForNewDay(barDate, closedBar.Open);

            var hr = closedBar.OpenTimeUtc.Hour;
            if (hr >= _settings.AsiaStartHourUtc && hr <= _settings.AsiaEndHourUtc)
                _asiaClosePrice = closedBar.Close;
        }

        /// <summary>
        /// 确认实际开仓成交后记录当日已开仓并重置持仓计数器（因为包含入场首根后开始计数）。
        /// </summary>
        public void RecordTradeOpened()
        {
            _tradedToday = true;
            _barsHeld = 0;
        }

        /// <summary>
        /// 在每根 M30 K 线收盘时推进状态机并输出动作决策（开仓或尾盘/时间止损）。
        /// </summary>
        /// <param name="closedBar">最新已收盘 M30 K 线。</param>
        /// <param name="hasM30Atr">M30 ATR 是否已有效就绪。</param>
        /// <param name="m30AtrPrice">M30 ATR(14) 价格差。</param>
        /// <param name="hasH1Regime">H1 波动率与趋势状态是否已就绪。</param>
        /// <param name="h1TrendDirection">已收盘 H1 EMA 趋势方向。</param>
        /// <param name="h1AtrBps">已收盘 H1 ATR(14) 基点比例。</param>
        /// <param name="hasOpenPosition">当前账户是否存在本策略在当前品种上的持仓。</param>
        /// <returns>本根收盘对应的策略决策。</returns>
        public MomentumDecision EvaluateClosedBar(
            ClosedBarSnapshot closedBar,
            bool hasM30Atr,
            double m30AtrPrice,
            bool hasH1Regime,
            int h1TrendDirection,
            double h1AtrBps,
            bool hasOpenPosition)
        {
            var barDate = closedBar.OpenTimeUtc.Date;
            if (barDate != _currentDateUtc)
                ResetForNewDay(barDate, closedBar.Open);

            var hr = closedBar.OpenTimeUtc.Hour;
            if (hr >= _settings.AsiaStartHourUtc && hr <= _settings.AsiaEndHourUtc)
                _asiaClosePrice = closedBar.Close;

            if (hasOpenPosition)
            {
                _barsHeld++;
                if (hr >= _settings.EodExitHourUtc || _barsHeld >= _settings.MaxHoldBars)
                {
                    var exitReason = hr >= _settings.EodExitHourUtc
                        ? $"EodExitHourUtc ({hr} >= {_settings.EodExitHourUtc})"
                        : $"MaxHoldBars ({_barsHeld}/{_settings.MaxHoldBars})";
                    return new MomentumDecision(
                        MomentumActionType.CloseSessionOrTimeExit,
                        closedBar.OpenTimeUtc,
                        0.0,
                        m30AtrPrice,
                        h1AtrBps,
                        h1TrendDirection,
                        0.0,
                        0.0,
                        exitReason);
                }

                return NoOp(closedBar.OpenTimeUtc, 0.0, m30AtrPrice, h1AtrBps, h1TrendDirection, "持仓等待止盈/止损/尾盘平仓");
            }

            _barsHeld = 0;

            if (hr != _settings.EntrySignalHourUtc)
                return NoOp(closedBar.OpenTimeUtc, 0.0, m30AtrPrice, h1AtrBps, h1TrendDirection, "非入场评估小时");

            if (_tradedToday)
                return NoOp(closedBar.OpenTimeUtc, 0.0, m30AtrPrice, h1AtrBps, h1TrendDirection, "当日已交易");

            if (double.IsNaN(_asiaClosePrice) || double.IsNaN(_dayOpenPrice) || _dayOpenPrice <= 0.0)
                return NoOp(closedBar.OpenTimeUtc, 0.0, m30AtrPrice, h1AtrBps, h1TrendDirection, "缺失亚盘收盘或日内开盘价");

            if (!hasM30Atr || double.IsNaN(m30AtrPrice) || m30AtrPrice <= 0.10)
                return NoOp(closedBar.OpenTimeUtc, 0.0, m30AtrPrice, h1AtrBps, h1TrendDirection, "M30 ATR 未就绪或过小");

            if (_settings.EnableH1VolGate)
            {
                if (!hasH1Regime || double.IsNaN(h1AtrBps) || h1AtrBps < _settings.MinH1AtrBps)
                    return NoOp(closedBar.OpenTimeUtc, 0.0, m30AtrPrice, h1AtrBps, h1TrendDirection, "H1 波动率未达门控阈值");
            }

            var asiaRetBps = (_asiaClosePrice - _dayOpenPrice) / _dayOpenPrice * 10000.0;
            var dir = asiaRetBps >= _settings.MinAsiaReturnBps
                ? 1
                : (asiaRetBps <= -_settings.MinAsiaReturnBps ? -1 : 0);

            if (dir == 0)
                return NoOp(closedBar.OpenTimeUtc, asiaRetBps, m30AtrPrice, h1AtrBps, h1TrendDirection, "亚盘净收益未达动量阈值");

            if (_settings.EnableH1TrendFilter)
            {
                if (!hasH1Regime || h1TrendDirection != dir)
                    return NoOp(closedBar.OpenTimeUtc, asiaRetBps, m30AtrPrice, h1AtrBps, h1TrendDirection, "未通过可选 H1 趋势同向过滤");
            }

            var slDist = _settings.StopLossAtrMult * m30AtrPrice;
            var tpDist = _settings.TakeProfitAtrMult * m30AtrPrice;
            if (slDist <= 0.10 || tpDist <= 0.05)
                return NoOp(closedBar.OpenTimeUtc, asiaRetBps, m30AtrPrice, h1AtrBps, h1TrendDirection, "计算的保护止损距离无效");

            var action = dir > 0 ? MomentumActionType.OpenLong : MomentumActionType.OpenShort;
            return new MomentumDecision(
                action,
                closedBar.OpenTimeUtc,
                asiaRetBps,
                m30AtrPrice,
                h1AtrBps,
                h1TrendDirection,
                slDist,
                tpDist,
                dir > 0 ? "亚盘正动量触发顺势做多" : "亚盘负动量触发顺势做空");
        }

        /// <summary>
        /// 切换新 UTC 自然日时重置基准开盘价与亚盘状态。
        /// </summary>
        /// <param name="newDateUtc">新的 UTC 日期。</param>
        /// <param name="dayOpen">当日首根 K 线开盘价。</param>
        private void ResetForNewDay(DateTime newDateUtc, double dayOpen)
        {
            _currentDateUtc = newDateUtc;
            _dayOpenPrice = dayOpen;
            _asiaClosePrice = double.NaN;
            _tradedToday = false;
            _barsHeld = 0;
        }

        /// <summary>
        /// 构造无操作观望决策。
        /// </summary>
        /// <param name="tsUtc">当前 K 线开盘 UTC 时间。</param>
        /// <param name="asiaRetBps">亚盘收益率（bps）。</param>
        /// <param name="m30Atr">M30 ATR。</param>
        /// <param name="h1AtrBps">H1 ATR 基点比例。</param>
        /// <param name="h1Dir">H1 方向。</param>
        /// <param name="reason">原因说明。</param>
        /// <returns>无操作决策。</returns>
        private static MomentumDecision NoOp(
            DateTime tsUtc,
            double asiaRetBps,
            double m30Atr,
            double h1AtrBps,
            int h1Dir,
            string reason)
        {
            return new MomentumDecision(MomentumActionType.None, tsUtc, asiaRetBps, m30Atr, h1AtrBps, h1Dir, 0.0, 0.0, reason);
        }
    }
}
