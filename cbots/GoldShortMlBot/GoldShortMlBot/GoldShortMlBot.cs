using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using cAlgo.API;
using GoldShortMlBot;
using GoldShortMlBot.Onnx;

namespace cAlgo.Robots
{
    /// <summary>
    /// 黄金 M5/M15 量价机器学习 cBot。Python 训练 LightGBM 并导出 ONNX，cBot 在已收盘 M5
    /// K 线上执行相同 28 项特征，结合 M15 趋势、价格行为、量比、RSI 和结构空间过滤。
    /// 只管理唯一 Label 仓位；每笔订单必带止损；不使用马丁、网格、摊平或无限加仓。
    /// </summary>
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class GoldShortMlBot : Robot
    {
        /// <summary>策略唯一标签，隔离其他 cBot 与人工仓位。</summary>
        private const string StrategyLabel = "EAHubs.GoldShortMl.M5.v1";
        private FeatureEngine _engine;
        private ScalerContract _scaler;
        private ModelInference _model;
        private DateTime _lastBarTime = DateTime.MinValue;
        private string _currentDay;
        private string _currentWeek;
        private double _dayStartEquity;
        private double _weekStartEquity;
        private int _tradesToday;
        private int _lossStreak;
        private DateTime _pauseUntil = DateTime.MinValue;
        private int _entryEngineCount = -1;
        private readonly HashSet<long> _partialClosed = new HashSet<long>();

        /// <summary>ONNX 模型路径；建议放在 cBot Files 目录。</summary>
        [Parameter("ONNX模型路径", DefaultValue = "model.onnx", Group = "AI模型")]
        public string ModelPath { get; set; }

        /// <summary>训练集 scaler 契约路径；必须与模型同一次训练导出。</summary>
        [Parameter("标准化文件路径", DefaultValue = "scaler.json", Group = "AI模型")]
        public string ScalerPath { get; set; }

        /// <summary>强信号概率阈值；达到后使用标准风险比例。</summary>
        [Parameter("强信号概率阈值", DefaultValue = 0.62, MinValue = 0.55, MaxValue = 0.90, Step = 0.01, Group = "AI模型")]
        public double StrongThreshold { get; set; }

        /// <summary>弱信号概率阈值；达到但低于强阈值时风险减半。</summary>
        [Parameter("弱信号概率阈值", DefaultValue = 0.55, MinValue = 0.50, MaxValue = 0.70, Step = 0.01, Group = "AI模型")]
        public double WeakThreshold { get; set; }

        /// <summary>量比最低门槛；低参与度信号不会开仓。</summary>
        [Parameter("最小量比", DefaultValue = 1.20, MinValue = 0.50, MaxValue = 5.00, Step = 0.05, Group = "信号过滤")]
        public double MinVolumeRatio { get; set; }

        /// <summary>结构空间最低 ATR 倍数；避免紧贴前高或前低追单。</summary>
        [Parameter("最小结构空间ATR", DefaultValue = 0.80, MinValue = 0.00, MaxValue = 5.00, Step = 0.10, Group = "信号过滤")]
        public double MinRoomAtr { get; set; }

        /// <summary>允许开仓的 UTC 起始小时（含）。</summary>
        [Parameter("交易开始小时UTC", DefaultValue = 7, MinValue = 0, MaxValue = 23, Step = 1, Group = "交易时段")]
        public int TradingStartHour { get; set; }

        /// <summary>允许开仓的 UTC 结束小时（不含），支持跨零点。</summary>
        [Parameter("交易结束小时UTC", DefaultValue = 22, MinValue = 0, MaxValue = 23, Step = 1, Group = "交易时段")]
        public int TradingEndHour { get; set; }

        /// <summary>单笔标准风险占净值百分比；弱信号和连续亏损时自动折半。</summary>
        [Parameter("单笔风险百分比", DefaultValue = 0.50, MinValue = 0.10, MaxValue = 1.00, Step = 0.05, Group = "风险管理")]
        public double RiskPercent { get; set; }

        /// <summary>ATR 止损倍数；每笔订单必须使用该保护止损。</summary>
        [Parameter("止损ATR倍数", DefaultValue = 1.20, MinValue = 1.00, MaxValue = 2.00, Step = 0.10, Group = "风险管理")]
        public double StopAtr { get; set; }

        /// <summary>初始止盈相对止损的盈亏比；默认 2R。</summary>
        [Parameter("初始止盈盈亏比", DefaultValue = 2.00, MinValue = 1.80, MaxValue = 5.00, Step = 0.10, Group = "风险管理")]
        public double RewardRisk { get; set; }

        /// <summary>最大允许实时点差（pip）；超限不下单。</summary>
        [Parameter("最大点差pip", DefaultValue = 35.0, MinValue = 0.1, MaxValue = 200.0, Step = 0.1, Group = "风险管理")]
        public double MaxSpreadPips { get; set; }

        /// <summary>当日净值回撤百分比上限；触及后当日停止开仓。</summary>
        [Parameter("单日最大亏损百分比", DefaultValue = 3.0, MinValue = 0.5, MaxValue = 10.0, Step = 0.5, Group = "风险管理")]
        public double MaxDailyLossPercent { get; set; }

        /// <summary>当周净值回撤百分比上限；触及后本周停止开仓。</summary>
        [Parameter("单周最大亏损百分比", DefaultValue = 6.0, MinValue = 1.0, MaxValue = 20.0, Step = 0.5, Group = "风险管理")]
        public double MaxWeeklyLossPercent { get; set; }

        /// <summary>每天最多开仓次数，防止过度交易。</summary>
        [Parameter("每日最大交易次数", DefaultValue = 10, MinValue = 1, MaxValue = 10, Step = 1, Group = "风险管理")]
        public int MaxDailyTrades { get; set; }

        /// <summary>最多同时持有的本策略仓位数；默认严格限制为一笔。</summary>
        [Parameter("最大策略持仓数", DefaultValue = 1, MinValue = 1, MaxValue = 3, Step = 1, Group = "风险管理")]
        public int MaxPositions { get; set; }

        /// <summary>时间止损检查的持仓 M5 K 线数。</summary>
        [Parameter("时间止损K线数", DefaultValue = 15, MinValue = 5, MaxValue = 48, Step = 1, Group = "持仓管理")]
        public int MaxHoldBars { get; set; }

        /// <summary>时间止损要求的最低浮盈 ATR 倍数，未达到则平仓。</summary>
        [Parameter("时间止损最低盈利ATR", DefaultValue = 0.30, MinValue = 0.00, MaxValue = 2.00, Step = 0.05, Group = "持仓管理")]
        public double TimeStopProfitAtr { get; set; }

        /// <summary>第一目标位 ATR 倍数；达到后平半仓并尝试把止损移到成本。</summary>
        [Parameter("第一目标位ATR", DefaultValue = 1.50, MinValue = 0.50, MaxValue = 5.00, Step = 0.10, Group = "持仓管理")]
        public double FirstTargetAtr { get; set; }

        /// <summary>启动时加载模型、预热特征并建立日周风控基准。</summary>
        protected override void OnStart()
        {
            if (WeakThreshold > StrongThreshold)
            {
                Print("弱信号阈值不能高于强信号阈值，停止。");
                Stop();
                return;
            }

            string normalizedSymbol = SymbolName.ToUpperInvariant();
            if (Bars.TimeFrame != TimeFrame.Minute5
                || (!normalizedSymbol.Contains("GOLD") && !normalizedSymbol.Contains("XAU")))
            {
                Print("冻结合同仅允许 GOLD/XAUUSD 的 M5 图表，当前为 " + SymbolName + " " + Bars.TimeFrame + "，停止。");
                Stop();
                return;
            }

            _engine = new FeatureEngine();
            int closedCount = Math.Max(0, Bars.Count - 1);
            for (int i = 0; i < closedCount; i++)
            {
                FeedBar(i);
            }
            if (closedCount > 0) _lastBarTime = Bars[closedCount - 1].OpenTime;

            try
            {
                string scalerJson = System.IO.File.ReadAllText(ScalerPath);
                _scaler = ScalerContract.Parse(scalerJson);
                if (_scaler == null || !_scaler.ValidateOrder(FeatureContract.Names))
                {
                    throw new InvalidDataException("scaler 特征顺序与 28 项冻结契约不一致。");
                }
                _model = new ModelInference();
                _model.Load(ModelPath, FeatureContract.Count);
            }
            catch (Exception ex)
            {
                Print("模型加载失败：" + ex.Message + "。为防止无模型交易，cBot 停止。");
                Stop();
                return;
            }

            ResetRiskAnchors(true);
            Positions.Closed += OnPositionClosed;
            Print("GoldShortMlBot 已启动；请仅在 GOLD/XAUUSD 的 M5 图表和模拟盘先行验证。");
        }

        /// <summary>每根已收盘 M5 K 线生成信号、管理时间止损并在全部风控通过后下单。</summary>
        protected override void OnBarClosed()
        {
            int index = Bars.Count - 2;
            if (index < 0 || Bars[index].OpenTime <= _lastBarTime) return;
            _lastBarTime = Bars[index].OpenTime;
            if (!FeedBar(index)) return;

            FeatureSnapshot snapshot;
            if (!_engine.TryGetLatest(out snapshot)) return;
            ManageTimeStop(snapshot);
            if (!PassPreTradeChecks()) return;

            double pUp;
            try
            {
                double[] input = _scaler.Standardize(FeatureContract.Names, snapshot.Values);
                if (input.Any(v => !FeatureEngine.IsFinite(v))) return;
                pUp = _model.Predict(input);
            }
            catch (Exception ex)
            {
                Print("模型推理失败：" + ex.Message);
                return;
            }

            EvaluateAndEnter(snapshot, pUp);
        }

        /// <summary>实时管理第一目标位；信号计算仍只在已收盘 K 线上执行。</summary>
        protected override void OnTick()
        {
            var position = GetStrategyPositions().FirstOrDefault();
            if (position == null || _partialClosed.Contains(position.Id) || _engine == null) return;
            FeatureSnapshot snapshot;
            if (!_engine.TryGetLatest(out snapshot) || snapshot.Atr <= 0) return;
            double triggerPips = FirstTargetAtr * snapshot.Atr / Symbols.GetSymbolInfo(SymbolName).PipSize;
            if (position.Pips < triggerPips) return;

            double closeVolume = Symbols.GetSymbolInfo(SymbolName).NormalizeVolumeInUnits(position.VolumeInUnits / 2.0, RoundingMode.Down);
            if (closeVolume >= Symbols.GetSymbolInfo(SymbolName).VolumeInUnitsMin && closeVolume < position.VolumeInUnits)
            {
                var partial = ClosePosition(position, closeVolume);
                if (!partial.IsSuccessful)
                {
                    Print("第一目标位减仓失败：" + partial.Error);
                    return;
                }
            }

            _partialClosed.Add(position.Id);
            var remaining = Positions.FirstOrDefault(x => x.Id == position.Id);
            if (remaining != null)
            {
                var move = ModifyPosition(remaining, remaining.EntryPrice, remaining.TakeProfit);
                if (!move.IsSuccessful) Print("移动止损到成本失败：" + move.Error);
            }
        }

        /// <summary>停止时注销事件并释放 ONNX Runtime 会话。</summary>
        protected override void OnStop()
        {
            Positions.Closed -= OnPositionClosed;
            if (_model != null) _model.Dispose();
        }

        /// <summary>记录 cTrader 运行时交易错误，禁止静默失败。</summary>
        /// <param name="error">平台错误对象。</param>
        protected override void OnError(Error error)
        {
            Print("运行时错误：Code=" + error.Code + " TradeResult=" + (error.TradeResult == null ? "无" : error.TradeResult.Error.ToString()));
        }

        /// <summary>把指定图表索引的已收盘 K 线送入纯 C# 特征引擎。</summary>
        /// <param name="index">Bars 索引。</param>
        /// <returns>数据合法且成功加入返回 true。</returns>
        private bool FeedBar(int index)
        {
            var b = Bars[index];
            return _engine.Feed(new MarketBar
            {
                Time = b.OpenTime,
                Open = b.Open,
                High = b.High,
                Low = b.Low,
                Close = b.Close,
                Volume = Bars.TickVolumes[index],
            });
        }

        /// <summary>应用趋势、形态、量比、RSI、结构空间和强弱概率规则。</summary>
        /// <param name="s">最新特征快照。</param>
        /// <param name="pUp">模型上涨概率。</param>
        private void EvaluateAndEnter(FeatureSnapshot s, double pUp)
        {
            double pDown = 1.0 - pUp;
            int direction = 0;
            double probability = 0.0;
            if (s.Trend15 == 1 && s.BullishPattern && s.VolumeRatio >= MinVolumeRatio
                && s.Rsi >= 40 && s.Rsi <= 65 && s.RoomUpAtr >= MinRoomAtr)
            {
                direction = 1;
                probability = pUp;
            }
            else if (s.Trend15 == -1 && s.BearishPattern && s.VolumeRatio >= MinVolumeRatio
                && s.Rsi >= 35 && s.Rsi <= 60 && s.RoomDownAtr >= MinRoomAtr)
            {
                direction = -1;
                probability = pDown;
            }

            if (direction == 0 || probability < WeakThreshold) return;
            bool weak = probability < StrongThreshold;
            ExecuteEntry(direction, probability, weak, s.Atr);
        }

        /// <summary>执行带止损止盈的风险百分比市价单，并检查 TradeResult。</summary>
        /// <param name="direction">1 买入，-1 卖出。</param>
        /// <param name="probability">方向对应概率。</param>
        /// <param name="weak">是否为弱信号；弱信号风险和目标均降级。</param>
        /// <param name="atr">信号时 ATR（价格单位）。</param>
        private void ExecuteEntry(int direction, double probability, bool weak, double atr)
        {
            var symbol = Symbols.GetSymbolInfo(SymbolName);
            double slPips = StopAtr * atr / symbol.PipSize;
            if (slPips <= 0) return;
            double riskScale = weak ? 0.5 : 1.0;
            if (_lossStreak >= 2) riskScale *= 0.5;
            double riskAmount = Account.Equity * RiskPercent / 100.0 * riskScale;
            double volume = RiskManager.NormalizeVolume(symbol, RiskManager.ComputeRiskVolume(riskAmount, slPips, symbol.PipValue));
            if (volume < symbol.VolumeInUnitsMin) return;

            double tpPips = weak ? atr / symbol.PipSize : slPips * RewardRisk;
            var tradeType = direction > 0 ? TradeType.Buy : TradeType.Sell;
            double basePrice = tradeType == TradeType.Buy ? Ask : Bid;
            var result = ExecuteMarketRangeOrder(tradeType, SymbolName, volume, MaxSpreadPips, basePrice,
                StrategyLabel, slPips, tpPips, "GoldML p=" + probability.ToString("F3") + (weak ? " weak" : " strong"));
            if (!result.IsSuccessful)
            {
                Print("开仓失败：" + result.Error);
                return;
            }

            _tradesToday++;
            _entryEngineCount = _engine.Count;
            Print("开仓成功：" + tradeType + " p=" + probability.ToString("F3") + " units=" + volume.ToString("F0"));
        }

        /// <summary>检查交易时段、点差、持仓数、日周损失、交易次数和连续亏损暂停。</summary>
        /// <returns>允许继续评估新订单返回 true。</returns>
        private bool PassPreTradeChecks()
        {
            ResetRiskAnchors(false);
            if (Server.Time < _pauseUntil) return false;
            if (!RiskManager.IsWithinSession(Server.Time.Hour, TradingStartHour, TradingEndHour)) return false;
            if (_tradesToday >= MaxDailyTrades) return false;
            if (GetStrategyPositions().Count >= MaxPositions) return false;
            if (_dayStartEquity - Account.Equity >= _dayStartEquity * MaxDailyLossPercent / 100.0) return false;
            if (_weekStartEquity - Account.Equity >= _weekStartEquity * MaxWeeklyLossPercent / 100.0) return false;
            var symbol = Symbols.GetSymbolInfo(SymbolName);
            return RiskManager.IsSpreadWithinLimit(Ask, Bid, symbol.PipSize, MaxSpreadPips);
        }

        /// <summary>达到时间止损根数且浮盈不足时关闭本策略仓位。</summary>
        /// <param name="s">最新 ATR 快照。</param>
        private void ManageTimeStop(FeatureSnapshot s)
        {
            if (_entryEngineCount < 0 || _engine.Count - _entryEngineCount < MaxHoldBars) return;
            var position = GetStrategyPositions().FirstOrDefault();
            if (position == null)
            {
                _entryEngineCount = -1;
                return;
            }
            double requiredPips = TimeStopProfitAtr * s.Atr / Symbols.GetSymbolInfo(SymbolName).PipSize;
            if (position.Pips < requiredPips)
            {
                var result = ClosePosition(position);
                if (!result.IsSuccessful) Print("时间止损平仓失败：" + result.Error);
            }
        }

        /// <summary>处理本策略平仓结果并执行连续亏损熔断。</summary>
        /// <param name="args">平台平仓事件。</param>
        private void OnPositionClosed(PositionClosedEventArgs args)
        {
            if (args.Position.Label != StrategyLabel || args.Position.SymbolName != SymbolName) return;
            _partialClosed.Remove(args.Position.Id);
            _entryEngineCount = -1;
            if (args.Position.NetProfit >= 0)
            {
                _lossStreak = 0;
                return;
            }

            _lossStreak++;
            if (_lossStreak >= 5)
            {
                _pauseUntil = Server.Time.Date.AddDays(7);
                Print("连续亏损达到5笔，暂停7天。");
            }
            else if (_lossStreak >= 3)
            {
                _pauseUntil = Server.Time.Date.AddDays(1);
                Print("连续亏损达到3笔，暂停至下一交易日。");
            }
        }

        /// <summary>返回当前品种且标签匹配的仓位，绝不操作其他策略或人工仓位。</summary>
        /// <returns>隔离后的仓位列表。</returns>
        private List<Position> GetStrategyPositions()
        {
            return Positions.Where(p => p.Label == StrategyLabel && p.SymbolName == SymbolName).ToList();
        }

        /// <summary>在日期或 ISO 周切换时从本 Label 历史成交重建风险状态，防止重启绕过熔断。</summary>
        /// <param name="force">启动时强制初始化。</param>
        private void ResetRiskAnchors(bool force)
        {
            DateTime dayStart = Server.Time.Date;
            int daysFromMonday = ((int)Server.Time.DayOfWeek + 6) % 7;
            DateTime weekStart = dayStart.AddDays(-daysFromMonday);
            string day = dayStart.ToString("yyyy-MM-dd");
            string week = weekStart.ToString("yyyy-MM-dd");
            if (force || day != _currentDay || week != _currentWeek)
            {
                _currentDay = day;
                _currentWeek = week;
                RebuildRiskFromHistory(dayStart, weekStart);
            }
        }

        /// <summary>从当前品种与策略 Label 的历史成交恢复日周盈亏、次数、连亏和暂停截止时间。</summary>
        /// <param name="dayStart">当前 UTC 交易日开始。</param>
        /// <param name="weekStart">当前 UTC 周一开始。</param>
        private void RebuildRiskFromHistory(DateTime dayStart, DateTime weekStart)
        {
            var allTrades = History.FindAll(StrategyLabel, SymbolName)
                .OrderBy(trade => trade.ClosingTime)
                .ToArray();
            var dayTrades = allTrades.Where(trade => trade.ClosingTime >= dayStart).ToArray();
            var weekTrades = allTrades.Where(trade => trade.ClosingTime >= weekStart).ToArray();
            _tradesToday = dayTrades.Length;
            _dayStartEquity = Account.Equity - dayTrades.Sum(trade => trade.NetProfit);
            _weekStartEquity = Account.Equity - weekTrades.Sum(trade => trade.NetProfit);

            _lossStreak = 0;
            for (int index = allTrades.Length - 1; index >= 0 && allTrades[index].NetProfit < 0; index--)
            {
                _lossStreak++;
            }

            _pauseUntil = DateTime.MinValue;
            if (allTrades.Length > 0 && _lossStreak >= 5)
            {
                _pauseUntil = allTrades[allTrades.Length - 1].ClosingTime.Date.AddDays(7);
            }
            else if (allTrades.Length > 0 && _lossStreak >= 3)
            {
                _pauseUntil = allTrades[allTrades.Length - 1].ClosingTime.Date.AddDays(1);
            }

            Print("风险状态恢复：今日交易=" + _tradesToday + " 连亏=" + _lossStreak
                + " 暂停至=" + (_pauseUntil == DateTime.MinValue ? "无" : _pauseUntil.ToString("yyyy-MM-dd HH:mm")));
        }
    }
}

