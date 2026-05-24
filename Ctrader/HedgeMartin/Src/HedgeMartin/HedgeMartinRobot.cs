using cAlgo.API;
using HedgeMartin.Config;
using HedgeMartin.Forms;
using HedgeMartin.Src.AddPosition;
using HedgeMartin.Src.ClosePosition;
using HedgeMartin.Src.Entry;
using HedgeMartin.Src.Hedge;
using HedgeMartin.Src.PositionStats;
using HedgeMartin.Src.Risk;
using HedgeMartin.Src.Signals;
using HedgeMartin.Src.State;

namespace HedgeMartin;

/// <summary>
/// cTrader 对冲马丁交易机器人入口，负责协调风控、信号、开仓、加仓、对冲和平仓模块。
/// </summary>
[Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
public sealed class HedgeMartinRobot : Robot
{
    /// <summary>
    /// 当前机器人实例使用的策略配置。
    /// </summary>
    private readonly StrategyConfig _config = new();

    /// <summary>
    /// 用于统计当前策略持仓的服务。
    /// </summary>
    private readonly PositionStatsManager _statsManager = new();

    /// <summary>
    /// 策略运行状态管理器。
    /// </summary>
    private readonly StrategyStateManager _state = new();

    /// <summary>
    /// 市场信号和多周期共振服务。
    /// </summary>
    private readonly MarketSignalService _signals = new();

    /// <summary>
    /// 风控评估器。
    /// </summary>
    private RiskManager _risk = null!;

    /// <summary>
    /// 初始入场策略。
    /// </summary>
    private EntryStrategy _entry = null!;

    /// <summary>
    /// 加仓策略。
    /// </summary>
    private AddPositionStrategy _add = null!;

    /// <summary>
    /// 对冲策略。
    /// </summary>
    private HedgeStrategy _hedge = null!;

    /// <summary>
    /// 平仓策略。
    /// </summary>
    private ClosePositionStrategy _close = null!;

    /// <summary>
    /// 初始化配置窗口和各策略模块。
    /// </summary>
    protected override void OnStart()
    {
        using (var form = new ConfigForm(_config))
        {
            if (form.ShowDialog() != DialogResult.OK)
            {
                Print("HedgeMartin config cancelled.");
                Stop();
                return;
            }
        }

        _config.Normalize();
        _risk = new RiskManager();
        _entry = new EntryStrategy(_signals);
        _add = new AddPositionStrategy(_signals);
        _hedge = new HedgeStrategy();
        _close = new ClosePositionStrategy();

        _state.OnStart(Account.Equity);
        _entry.OnStart(this, _config);
        Print("HedgeMartin started with WinForm config.");
    }

    /// <summary>
    /// 在每根 K 线收盘后执行主要策略流程。
    /// </summary>
    protected override void OnBarClosed()
    {
        _state.UpdateDailyEquity(Server.Time, Account.Equity);
        var stats = _statsManager.Calculate(this, _config.Label);
        _state.SyncWithPositions(!stats.HasNoPositions);

        var risk = _risk.Evaluate(this, _config, stats, _state);
        if (risk.ShouldStopTrading)
        {
            _close.Execute(this, _config, stats, _state);
            return;
        }

        if (_close.Execute(this, _config, stats, _state))
        {
            return;
        }

        stats = _statsManager.Calculate(this, _config.Label);
        if (stats.HasNoPositions && risk.CanOpen)
        {
            _entry.Execute(this, _config, stats, _state);
            return;
        }

        stats = _statsManager.Calculate(this, _config.Label);
        var hedgeDecision = _hedge.Evaluate(this, _config, stats, _state);
        if (hedgeDecision.ShouldHedge && risk.CanHedge)
        {
            _state.OnHedgeRequested(hedgeDecision.Reason, hedgeDecision.Lot, Bars.Count - 2);
            _hedge.Execute(this, _config, hedgeDecision, _state);
            return;
        }

        stats = _statsManager.Calculate(this, _config.Label);
        if (!stats.HasNoPositions && risk.CanAdd)
        {
            var addDecision = _add.Evaluate(this, _config, stats, _state);
            _add.Execute(this, _config, addDecision, _state);
        }
    }

    /// <summary>
    /// 在每个 tick 上执行日内权益更新和硬亏损保护。
    /// </summary>
    protected override void OnTick()
    {
        _state.UpdateDailyEquity(Server.Time, Account.Equity);
        var stats = _statsManager.Calculate(this, _config.Label);
        if (!stats.HasNoPositions && stats.NetProfit <= -_config.MaxFloatingLossMoney)
        {
            _close.Execute(this, _config, stats, _state);
        }
    }
}
