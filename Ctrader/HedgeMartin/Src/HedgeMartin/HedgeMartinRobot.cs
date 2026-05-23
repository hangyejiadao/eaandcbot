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

[Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
public sealed class HedgeMartinRobot : Robot
{
    private readonly StrategyConfig _config = new();
    private readonly PositionStatsManager _statsManager = new();
    private readonly StrategyStateManager _state = new();
    private readonly MarketSignalService _signals = new();
    private RiskManager _risk = null!;
    private EntryStrategy _entry = null!;
    private AddPositionStrategy _add = null!;
    private HedgeStrategy _hedge = null!;
    private ClosePositionStrategy _close = null!;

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
