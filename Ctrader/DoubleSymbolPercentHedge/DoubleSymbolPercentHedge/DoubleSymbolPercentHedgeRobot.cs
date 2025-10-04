using cAlgo.API;
using cAlgo.API.Internals;

using PercentHedgeApp.Enums;

namespace PercentHedgeApp
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class DoubleSymbolPercentHedgeRobot : Robot
    {
        // 参数设置


        [Parameter("从品种", DefaultValue = "AUDUSD")]
        public string SlaveSymbolName { get; set; }



        [Parameter("止损百分比", DefaultValue = 0.5, MinValue = 0.1)]
        public double StopLossPercent { get; set; }

        [Parameter("止盈百分比", DefaultValue = 0.3, MinValue = 0.1)]
        public double TakeProfitPercent { get; set; }



        [Parameter("历史K线数量", DefaultValue = 200, MinValue = 50)]
        public int HistoricalBarsCount { get; set; }


        [Parameter("时间框架", DefaultValue = "Minute5")]
        public TimeFrame DataTimeFrame { get; set; }



        [Parameter("低于多少百分比", DefaultValue = 20)]
        public double MinPercent { get; set; }



        [Parameter("低于多少主品种", DefaultValue = TradeType.Buy)]

        public TradeType UnderMainTradeType { get; set; }



        [Parameter("低于多少从品种", DefaultValue = TradeType.Sell)]
        public TradeType UnderSlaveTradeType { get; set; }



        [Parameter("止盈类型", DefaultValue = ProfitTakeTypeEnum.Money)]
        public ProfitTakeTypeEnum ProfitTakeType { get; set; } = ProfitTakeTypeEnum.Money;


        [Parameter("止盈金额", DefaultValue = 5)]
        public double ProfitMoney { get; set; } = 5;



        [Parameter("高于最大百分比主品种开仓方向", DefaultValue = TradeType.Sell)]

        public TradeType UperMainTradeType { get; set; }



        [Parameter("高于最大百分比从品种开仓方向", DefaultValue = TradeType.Buy)]
        public TradeType UperSlaveTradeType { get; set; }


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
        private readonly Dictionary<DateTime, double> _spreadHistory = new Dictionary<DateTime, double>();



        private MainForm form;

        protected override void OnStart()
        {
            form = new MainForm(Symbol.Name, SlaveSymbolName, this);

            var result = System.Diagnostics.Debugger.Launch();

            if (result is false)
            {
                Print("Debugger launch failed");
            }
            // 初始化交易品种
            _primarySymbol = Symbols.GetSymbol(Symbol.Name);
            _secondarySymbol = Symbols.GetSymbol(SlaveSymbolName);

            if (_primarySymbol == null || _secondarySymbol == null)
            {
                Print("错误: 无法获取交易品种");
                Stop();
            }

            // 加载历史数据
            LoadHistoricalData();

            // 计算初始交易量
            //CalculateVolumes();

            Print("机器人已启动");
            Print($"监控品种: {Symbol.Name} 和 {SlaveSymbolName}");
            Print($"历史K线数: {HistoricalBarsCount}, 时间框架: {DataTimeFrame}");
            Print($"价差统计: 均值={_meanSpread}%, 标准差={_stdDevSpread}%");
            Print($"动态阈值: {_lowerThreshold}% 至 {_upperThreshold}%");


            var thread = new Thread(() =>
            {


                _ = form.ShowDialog();
            });

            thread.SetApartmentState(ApartmentState.STA);

            thread.Start();


        }

        private void LoadHistoricalData()
        {
            // 获取主品种历史数据
            var primaryBars = MarketData.GetBars(DataTimeFrame, Symbol.Name);
            var secondaryBars = MarketData.GetBars(DataTimeFrame, SlaveSymbolName);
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
            var primaryBarDatas = primaryBars.Take(HistoricalBarsCount).ToList();
            var secondBarDatas = secondaryBars.Take(HistoricalBarsCount).ToList();

            // 计算历史价差
            for (int i = 0; i < HistoricalBarsCount; i++)
            {
                var primarybar = primaryBarDatas[i];
                var secondarybar = secondBarDatas[i];
                // 使用收盘价计算价差
                double spread = primarybar.Close - secondarybar.Close;
                _spreadHistory.TryAdd(primarybar.OpenTime, spread);
            }


        }





        protected override void OnBar()
        {
            Print("OnBar");
            // 每根新K线更新一次历史数据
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
            double normalizedSpread = bid1 - bid2;
            _lastSpread = normalizedSpread;

            // 显示实时价差和统计信息
            string spreadInfo = $"当前价差: {normalizedSpread:F4}%\n" +
                               $"历史均值: {_meanSpread:F4}% ± {_stdDevSpread:F4}%\n" +
                               $"交易阈值: {_lowerThreshold:F4}% - {_upperThreshold:F4}%";


            // 检查是否有持仓
            var positions = Positions.FindAll(LabelPrefix + Symbol.Name + SlaveSymbolName);

            // 无持仓时检查入场条件
            if (!positions.Any())
            {
                CheckEntryConditions(normalizedSpread);
            }
            else
            {
                // 持仓时检查出场条件

            }

        }

        protected override void OnBarClosed()
        {
            Print("OnBarClose");
            base.OnBarClosed();
        }



        protected override void OnTick()
        {
            ProfitClose();
            Print("OnClick");
            form.SetPrice(Symbol, _secondarySymbol);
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
            double normalizedSpread = bid1 - bid2;
            _lastSpread = normalizedSpread;

            ProfitClose();

        }


        private void ProfitClose()
        {
            var _sum = Positions.Select(x => x.GrossProfit).Sum();
            if (ProfitTakeType == ProfitTakeTypeEnum.Money)
            {
                if (_sum >= ProfitMoney)
                {
                    foreach (var item in Positions)
                    {
                        ClosePositionAsync(item);
                    }
                }
            }
        }



        private void CheckEntryConditions(double spread)
        {
            // 价差超过动态阈值时入场
            var _maxValue = _spreadHistory.Max(x => x.Value);
            var _minValue = _spreadHistory.Min(x => x.Value);
            var _distance = _maxValue - _minValue;
            if ((spread - _minValue) / _distance <= MinPercent / 100)
            {
                ExecuteMarketOrders(HedgeType.UnderMinPercent);
                Print($"入场交易，价差: {spread:F4}% (阈值: {_lowerThreshold:F4}%-{_upperThreshold:F4}%)");
            }
            else if ((spread - _minValue) / _distance >= MinPercent / 100)
            {
                ExecuteMarketOrders(HedgeType.UpperMaxPercent);
                Print($"入场交易，价差: {spread:F4}% (阈值: {_lowerThreshold:F4}%-{_upperThreshold:F4}%)");

            }
        }

        private void ExecuteMarketOrders(HedgeType mHedgeType)
        {
            // 确保交易量有效
            if (_calculatedVolume1 <= _primarySymbol.VolumeInUnitsMin || _calculatedVolume2 <= _secondarySymbol.VolumeInUnitsMin)
            {
                Print($"错误: 无效交易量 ({Symbol.Name}:{_calculatedVolume1}, {SlaveSymbolName}:{_calculatedVolume2})");
                return;
            }

            // 执行对冲交易
            if (mHedgeType == HedgeType.UnderMinPercent)
            {
                TradeType primaryTrade = UnderMainTradeType;
                TradeType secondaryTrade = UnderSlaveTradeType;

                // 计算止损止盈点数（基于百分比）
                int slPoints1 = (int)(_primarySymbol.Ask * StopLossPercent / 100 / _primarySymbol.PipSize);
                int tpPoints1 = (int)(_primarySymbol.Ask * TakeProfitPercent / 100 / _primarySymbol.PipSize);

                int slPoints2 = (int)(_secondarySymbol.Ask * StopLossPercent / 100 / _secondarySymbol.PipSize);
                int tpPoints2 = (int)(_secondarySymbol.Ask * TakeProfitPercent / 100 / _secondarySymbol.PipSize);

                // 执行交易
                var result1 = ExecuteMarketOrder(primaryTrade, _primarySymbol.Name, _calculatedVolume1,
                    LabelPrefix + Symbol.Name + SlaveSymbolName, slPoints1, tpPoints1);

                var result2 = ExecuteMarketOrder(secondaryTrade, _secondarySymbol.Name, _calculatedVolume2,
                    LabelPrefix + Symbol.Name + SlaveSymbolName, slPoints2, tpPoints2);

                if (result1.IsSuccessful && result2.IsSuccessful)
                {
                    _positionEntryTime = Server.Time;
                    Print($"交易执行成功: {Symbol.Name} {_calculatedVolume1:F2}, {SlaveSymbolName} {_calculatedVolume2:F2}");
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
            else
            {

                TradeType primaryTrade = UperMainTradeType;
                TradeType secondaryTrade = UperSlaveTradeType;

                // 计算止损止盈点数（基于百分比）
                int slPoints1 = (int)(_primarySymbol.Ask * StopLossPercent / 100 / _primarySymbol.PipSize);
                int tpPoints1 = (int)(_primarySymbol.Ask * TakeProfitPercent / 100 / _primarySymbol.PipSize);

                int slPoints2 = (int)(_secondarySymbol.Ask * StopLossPercent / 100 / _secondarySymbol.PipSize);
                int tpPoints2 = (int)(_secondarySymbol.Ask * TakeProfitPercent / 100 / _secondarySymbol.PipSize);

                // 执行交易
                var result1 = ExecuteMarketOrder(primaryTrade, _primarySymbol.Name, _calculatedVolume1,
                    LabelPrefix + Symbol.Name + SlaveSymbolName, slPoints1, tpPoints1);

                var result2 = ExecuteMarketOrder(secondaryTrade, _secondarySymbol.Name, _calculatedVolume2,
                    LabelPrefix + Symbol.Name + SlaveSymbolName, slPoints2, tpPoints2);

                if (result1.IsSuccessful && result2.IsSuccessful)
                {
                    _positionEntryTime = Server.Time;
                    Print($"交易执行成功: {Symbol.Name} {_calculatedVolume1:F2}, {SlaveSymbolName} {_calculatedVolume2:F2}");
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

        }


        public void CloseMainSymbol(TradeType mainTradeType)
        {
            BeginInvokeOnMainThread(() =>
            {
                foreach (var item in Positions)
                {
                    if (mainTradeType == TradeType.Buy)
                    {
                        if (item.Symbol.Name == Symbol.Name)
                        {
                            if (item.TradeType == TradeType.Buy)
                            {
                                ClosePositionAsync(item);
                            }
                        }
                        else if (item.Symbol.Name == SlaveSymbolName)
                        {
                            if (item.TradeType == TradeType.Sell)
                            {
                                ClosePositionAsync(item);
                            }
                        }
                    }
                    else if (mainTradeType == TradeType.Sell)
                    {
                        if (item.Symbol.Name == Symbol.Name)
                        {
                            if (item.TradeType == TradeType.Sell)
                            {
                                ClosePositionAsync(item);
                            }
                        }
                        else if (item.Symbol.Name == SlaveSymbolName)
                        {
                            if (item.TradeType == TradeType.Buy)
                            {
                                ClosePositionAsync(item);
                            }
                        }
                    }
                }
            });
         



        }

        protected override void OnStop()
        {
            Print("机器人已停止");

        }
    }
}