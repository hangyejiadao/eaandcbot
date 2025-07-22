using System;
using System.Linq;
using System.Collections.Generic;
using cAlgo.API;
using cAlgo.API.Indicators;
using cAlgo.API.Internals;
using cAlgo.Indicators;
using Button = cAlgo.API.Button;
using System.Diagnostics;
using System.Threading.Tasks;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class PairArbitrageHistorical : Robot
    {
        // 参数设置
        [Parameter("主品种", DefaultValue = "EURUSD")]
        public string PrimarySymbolName { get; set; }

        [Parameter("从品种", DefaultValue = "GBPUSD")]
        public string SecondarySymbolName { get; set; }

        [Parameter("基础货币量", DefaultValue = 10000, MinValue = 1000)]
        public double BaseVolume { get; set; }

        [Parameter("止损百分比", DefaultValue = 0.5, MinValue = 0.1)]
        public double StopLossPercent { get; set; }

        [Parameter("止盈百分比", DefaultValue = 0.3, MinValue = 0.1)]
        public double TakeProfitPercent { get; set; }

        [Parameter("最大持仓时间 (分钟)", DefaultValue = 60, MinValue = 1)]
        public int MaxTradeDuration { get; set; }

        [Parameter("历史K线数量", DefaultValue = 200, MinValue = 50)]
        public int HistoricalBarsCount { get; set; }

        [Parameter("标准差倍数", DefaultValue = 2.0, MinValue = 1.0)]
        public double StdDevMultiplier { get; set; }

        [Parameter("最小价差百分比", DefaultValue = 0.5, MinValue = 0.1)]
        public double MinSpreadPercent { get; set; }

        [Parameter("时间框架", DefaultValue = "Minute5")]
        public TimeFrame DataTimeFrame { get; set; }

        private Symbol _primarySymbol, _secondarySymbol;
        private double _lastSpread;
        private const string LabelPrefix = "PairArbHist_";
        private DateTime _positionEntryTime;
        private double _calculatedVolume1, _calculatedVolume2;

        // 历史数据存储
        private double _meanSpread;
        private double _stdDevSpread;
        private double _upperThreshold;
        private double _lowerThreshold;
        private bool _dataLoaded;

        // 用于计算统计的数据序列
        private readonly List<double> _spreadHistory = new List<double>();

        protected override void OnStart()
        {
            var result = System.Diagnostics.Debugger.Launch();

            if (result is false)
            {
                Print("Debugger launch failed");
            }
            // 初始化交易品种
            _primarySymbol = Symbols.GetSymbol(PrimarySymbolName);
            _secondarySymbol = Symbols.GetSymbol(SecondarySymbolName);

            if (_primarySymbol == null || _secondarySymbol == null)
            {
                Print("错误: 无法获取交易品种");
                Stop();
            }

            // 加载历史数据
            LoadHistoricalData();

            // 计算初始交易量
            CalculateVolumes();

            Print("机器人已启动");
            Print($"监控品种: {PrimarySymbolName} 和 {SecondarySymbolName}");
            Print($"历史K线数: {HistoricalBarsCount}, 时间框架: {DataTimeFrame}");
            Print($"价差统计: 均值={_meanSpread:F4}%, 标准差={_stdDevSpread:F4}%");
            Print($"动态阈值: {_lowerThreshold:F4}% 至 {_upperThreshold:F4}%");
        }

        private async Task LoadHistoricalData()
        {
            // 获取主品种历史数据
            var primaryBars = MarketData.GetBars(DataTimeFrame, PrimarySymbolName);
            var secondaryBars = MarketData.GetBars(DataTimeFrame, SecondarySymbolName);
            if (primaryBars.Count < HistoricalBarsCount || secondaryBars.Count < HistoricalBarsCount)
            {
                primaryBars.LoadMoreHistory();
                secondaryBars.LoadMoreHistory();
            }

            if (primaryBars.Count < HistoricalBarsCount || secondaryBars.Count < HistoricalBarsCount)
            {
                Print($"错误: 历史数据不足 (需要: {HistoricalBarsCount}, 实际: {primaryBars.Count}/{secondaryBars.Count})");
                return;
            }

            // 计算历史价差
            for (int i = 0; i < HistoricalBarsCount; i++)
            {
                if (primaryBars.Count > i&&secondaryBars.Count>1)
                {
                    var primaryBar = primaryBars[primaryBars.Count - 1 - i];
                    var secondaryBar = secondaryBars[secondaryBars.Count - 1 - i];
                    // 使用收盘价计算价差
                    double spread = (primaryBar.Close - secondaryBar.Close);
                    _spreadHistory.Add(spread);
                }                
            }

            // 计算统计指标
            CalculateSpreadStatistics();
            _dataLoaded = true;
        }

        private void CalculateSpreadStatistics()
        {
            if (_spreadHistory.Count == 0) return;

            // 计算均值
            _meanSpread = _spreadHistory.Average();

            // 计算标准差
            double sumOfSquares = _spreadHistory.Sum(d => Math.Pow(d - _meanSpread, 2));
            _stdDevSpread = Math.Sqrt(sumOfSquares / _spreadHistory.Count);

            // 计算动态阈值
            _upperThreshold = _meanSpread + StdDevMultiplier * _stdDevSpread;
            _lowerThreshold = _meanSpread - StdDevMultiplier * _stdDevSpread;

            // 确保最小价差
            if (Math.Abs(_upperThreshold - _meanSpread) < MinSpreadPercent)
                _upperThreshold = _meanSpread + MinSpreadPercent;

            if (Math.Abs(_meanSpread - _lowerThreshold) < MinSpreadPercent)
                _lowerThreshold = _meanSpread - MinSpreadPercent;
        }

        private void CalculateVolumes()
        {
            // 获取点值（每标准手1点的价值）
            double pipValue1 = _primarySymbol.PipValue;
            double pipValue2 = _secondarySymbol.PipValue;

            if (pipValue1 <= 0 || pipValue2 <= 0)
            {
                Print("错误: 无法获取有效的点值");
                return;
            }

            // 计算从品种相对于主品种的交易量
            _calculatedVolume1 = BaseVolume;
            _calculatedVolume2 = (pipValue1 / pipValue2) * _calculatedVolume1;

            // 标准化交易量到可交易单位
            _calculatedVolume1 = _primarySymbol.NormalizeVolumeInUnits(_calculatedVolume1);
            _calculatedVolume2 = _secondarySymbol.NormalizeVolumeInUnits(_calculatedVolume2);

            Print($"交易量计算: {PrimarySymbolName} = {_calculatedVolume1:F2}, {SecondarySymbolName} = {_calculatedVolume2:F2}");
        }


        protected override void OnBar()
        {
            // 每根新K线更新一次历史数据
            if (Bars.Count % 10 == 0) // 每10根K线更新一次统计
            {
                UpdateSpreadHistory();
                CalculateSpreadStatistics();
            }

            // 每30分钟重新计算一次交易量（应对点值变化）
            if (Server.Time.Minute % 30 == 0)
            {
                CalculateVolumes();
            }
        }

        private void UpdateSpreadHistory()
        {
            // 移除最旧的数据
            if (_spreadHistory.Count >= HistoricalBarsCount)
                _spreadHistory.RemoveAt(0);

            // 添加最新数据（使用前一根K线的收盘价）
            int lastIndex = Bars.ClosePrices.Count - 2; // 前一根K线

            if (lastIndex >= 0)
            {
                double primaryClose = Bars.ClosePrices[lastIndex];

                // 获取从品种的对应K线
                var secondaryBars = MarketData.GetBars(DataTimeFrame, SecondarySymbolName);
                //int secondaryIndex = secondaryBars.OpenTimes.ToList().FindLastIndex(Bars.OpenTimes[lastIndex]);

                //if (secondaryIndex >= 0)
                //{
                //    double secondaryClose = secondaryBars.ClosePrices[secondaryIndex];
                //    double spread = (primaryClose / secondaryClose - 1) * 100;
                //    _spreadHistory.Add(spread);
                //}
            }
        }

        protected override void OnTick()
        {
            if (!_dataLoaded) return;
            if (_primarySymbol == null || _secondarySymbol == null) return;

            // 获取实时报价
            var bid1 = _primarySymbol.Bid;
            var ask1 = _primarySymbol.Ask;
            var bid2 = _secondarySymbol.Bid;
            var ask2 = _secondarySymbol.Ask;

            if (bid1 == 0 || ask1 == 0 || bid2 == 0 || ask2 == 0)
                return;

            // 计算标准化价差（百分比）
            double normalizedSpread = (ask1 / bid2 - 1) * 100;
            _lastSpread = normalizedSpread;

            // 显示实时价差和统计信息
            string spreadInfo = $"当前价差: {normalizedSpread:F4}%\n" +
                               $"历史均值: {_meanSpread:F4}% ± {_stdDevSpread:F4}%\n" +
                               $"交易阈值: {_lowerThreshold:F4}% - {_upperThreshold:F4}%";

            ChartObjects.DrawText("spreadInfo", spreadInfo, StaticPosition.TopLeft,
                normalizedSpread > _upperThreshold || normalizedSpread < _lowerThreshold ?
                Colors.Red : Colors.Yellow);

            // 检查是否有持仓
            var positions = Positions.FindAll(LabelPrefix + PrimarySymbolName + SecondarySymbolName);

            // 无持仓时检查入场条件
            if (!positions.Any())
            {
                CheckEntryConditions(normalizedSpread);
            }
            else
            {
                // 持仓时检查出场条件
                CheckExitConditions(positions, normalizedSpread);
            }
        }

        private void CheckEntryConditions(double spread)
        {
            // 价差超过动态阈值时入场
            if (spread > _upperThreshold || spread < _lowerThreshold)
            {
                ExecuteMarketOrders(spread > _upperThreshold);
                Print($"入场交易，价差: {spread:F4}% (阈值: {_lowerThreshold:F4}%-{_upperThreshold:F4}%)");
            }
        }

        private void ExecuteMarketOrders(bool isPrimaryOverpriced)
        {
            // 确保交易量有效
            if (_calculatedVolume1 <= _primarySymbol.VolumeInUnitsMin || _calculatedVolume2 <= _secondarySymbol.VolumeInUnitsMin)
            {
                Print($"错误: 无效交易量 ({PrimarySymbolName}:{_calculatedVolume1}, {SecondarySymbolName}:{_calculatedVolume2})");
                return;
            }

            // 执行对冲交易
            TradeType primaryTrade = isPrimaryOverpriced ? TradeType.Sell : TradeType.Buy;
            TradeType secondaryTrade = isPrimaryOverpriced ? TradeType.Buy : TradeType.Sell;

            // 计算止损止盈点数（基于百分比）
            int slPoints1 = (int)(_primarySymbol.Ask * StopLossPercent / 100 / _primarySymbol.PipSize);
            int tpPoints1 = (int)(_primarySymbol.Ask * TakeProfitPercent / 100 / _primarySymbol.PipSize);

            int slPoints2 = (int)(_secondarySymbol.Ask * StopLossPercent / 100 / _secondarySymbol.PipSize);
            int tpPoints2 = (int)(_secondarySymbol.Ask * TakeProfitPercent / 100 / _secondarySymbol.PipSize);

            // 执行交易
            var result1 = ExecuteMarketOrder(primaryTrade, _primarySymbol.Name, _calculatedVolume1,
                LabelPrefix + PrimarySymbolName + SecondarySymbolName, slPoints1, tpPoints1);

            var result2 = ExecuteMarketOrder(secondaryTrade, _secondarySymbol.Name, _calculatedVolume2,
                LabelPrefix + PrimarySymbolName + SecondarySymbolName, slPoints2, tpPoints2);

            if (result1.IsSuccessful && result2.IsSuccessful)
            {
                _positionEntryTime = Server.Time;
                Print($"交易执行成功: {PrimarySymbolName} {_calculatedVolume1:F2}, {SecondarySymbolName} {_calculatedVolume2:F2}");
            }
            else
            {
                Print($"交易执行失败: {result1.Error} | {result2.Error}");

                // 如果只有一个订单成功，关闭它
                if (result1.IsSuccessful)
                    ClosePosition(result1.Position);
                if (result2.IsSuccessful)
                    ClosePosition(result2.Position);
            }
        }

        private void CheckExitConditions(Position[] positions, double currentSpread)
        {
            // 计算持仓时间
            var duration = Server.Time - _positionEntryTime;

            // 条件1: 价差回归到均值附近
            bool spreadClosed = currentSpread > (_meanSpread - 0.5 * _stdDevSpread) &&
                              currentSpread < (_meanSpread + 0.5 * _stdDevSpread);

            // 条件2: 达到最大持仓时间
            bool timeExpired = duration.TotalMinutes > MaxTradeDuration;

            // 条件3: 整体盈亏达到目标
            double totalProfit = positions.Sum(p => p.NetProfit);
            bool profitTargetReached = totalProfit > BaseVolume * TakeProfitPercent / 100;

            if (spreadClosed || timeExpired || profitTargetReached)
            {
                foreach (var position in positions)
                {
                    ClosePosition(position);
                }
                Print($"平仓: 价差={currentSpread:F4}% (均值={_meanSpread:F4}%), " +
                      $"持仓时间={duration.TotalMinutes:F1}分钟, 利润={totalProfit:F2}");
            }
        }

        protected override void OnStop()
        {
            Print("机器人已停止");
            ChartObjects.RemoveAllObjects();
        }
    }
}