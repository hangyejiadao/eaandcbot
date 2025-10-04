using cAlgo.API;
using cAlgo.API.Internals;

using DoubleOilHedge.Helper;
using DoubleOilHedge.Models;

using Newtonsoft.Json;

using MessageBox = cAlgo.API.MessageBox;

namespace DoubleOilHedge {

    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class DoubleHedgeRobot : Robot {

        /// <summary>
        /// 从品种山
        /// </summary>
        [Parameter("从品种", DefaultValue = "SpotBrent")]
        public string SlaveSymbol { get; set; }




        [Parameter("是否微信通知", DefaultValue = true)]
        public bool IsActiveWorkWechatNotify { get; set; }


        [Parameter("微信通知地址", DefaultValue = "")]
        public string WorkWechatNotifyUrl { get; set; }



        Symbol slaveSymbol;
        private HedgeForm form;



        protected override void OnStart() {
#if DEBUG
            System.Diagnostics.Debugger.Launch();
            Print("Debugging");
#else
    Print("Not Debugging");
#endif
            ///创建订单
            ///
            Positions.Opened += (e) => {
                Console.WriteLine(e);
            };

            PendingOrders.Created +=
                (e) => {
                    Console.WriteLine(e);
                };
            //订单修改回调1
            PendingOrders.Modified +=
               (e) => {
                   Console.WriteLine(e);
               };
            ///平仓回调
            PendingOrders.Cancelled +=
                     (e) => {
                         Console.WriteLine(e);

                     };
            try {
                
                form = new HedgeForm(Symbol.Name, SlaveSymbol, this);
                var defaultPath = StringConsts.DefaultRobotPath + "/" + StringConsts.DefaultFile;
                if (File.Exists(defaultPath)) {
                    var json = File.ReadAllText(defaultPath);
                    var _strategy = JsonConvert.DeserializeObject<HedgeStrategy>(json);
                    form._hedgeStrategy = _strategy;

                }
                var thread = new Thread(() => {
                    var res = form.ShowDialog();
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
            } catch (Exception ex) {
                MessageBox.Show(ex.ToString());
                throw;
            }

            base.OnStart();
        }

        private SortedDictionary<double, OrderDetailInfo> Dicts = new SortedDictionary<double, OrderDetailInfo>();
        protected override void OnTick() {

            slaveSymbol = Symbols.GetSymbol(SlaveSymbol);
            if (slaveSymbol != null) {
                form.UpdatePrice(Symbol.Ask, Symbol.Bid, slaveSymbol.Ask, slaveSymbol.Bid,
                    Account.Balance, Account.UnrealizedGrossProfit);
                Execute(form._hedgeStrategy);
            }
            while (form.EventBus.Any()) {
                var ation = form.EventBus.Dequeue();
                if (ation.EventType == EventType.HedBuy) {
                    OrderSend(TradeType.Buy, ation.ManLot);
                } else if (ation.EventType == EventType.HedSell) {
                    OrderSend(TradeType.Sell, ation.ManLot);
                } else if (ation.EventType == EventType.CloseAll) {
                    CloseAll();
                }
            }


        }

        private void CloseAll() {
            foreach (var position in Positions) {
                ClosePosition(position);
            }
        }

        void OrderSend(TradeType tType, double mainLot) {

            if (mainLot != 0) {
                var res = ExecuteMarketOrder(tType, Symbol.Name, mainLot*100);

                if (tType == TradeType.Buy) {
                    var dd = ExecuteMarketOrder(TradeType.Sell, SlaveSymbol, mainLot * 100);
                } else if (tType == TradeType.Sell) {
                    ExecuteMarketOrder(TradeType.Buy, SlaveSymbol, mainLot * 100);
                }
            }
        }


        public void Execute(HedgeStrategy hedgeStrategy) {
            var difvalue = GetDoubleSymbolBidDIFValue();
            if (hedgeStrategy != null) {
                var _maxStrategy = hedgeStrategy.OpenConditionStrategy.MaxStrategy;
                if (_maxStrategy.IsActive) {
                    //如果存在加仓条件
                    var exists = Positions.Any(x => x.SymbolName == Symbol.Name && x.TradeType == _maxStrategy.MainSymbolTrade);
                    if (!exists) {
                        if (difvalue >= _maxStrategy.MaxValue) {
                            var detail = new OrderDetailInfo();
                            detail.DiffValue = difvalue;
                            detail.StrategyType = StrategyTypeEnum.Expand;
                            detail.StartTime = DateTime.Now;
                            var mainTradeOperation = ExecuteMarketOrder(_maxStrategy.MainSymbolTrade, Symbol.Name, _maxStrategy.PositionSet.MainPositionSize);
                            var slaveTradeOperation = ExecuteMarketOrder(_maxStrategy.SlaveSymbolTrade, SlaveSymbol, _maxStrategy.PositionSet.SlavePositionSize);
                            if (mainTradeOperation.IsSuccessful && slaveTradeOperation.IsSuccessful) {
                                Dicts.Add(difvalue, detail);
                            }
                        }
                    }
                }
                var _minStrategy = hedgeStrategy.OpenConditionStrategy.MinStrategy;
                if (_minStrategy.IsActive) {
                    difvalue = GetDoubleSymbolBidDIFValue();
                    var exists = Positions.Any(x => x.SymbolName == Symbol.Name && x.TradeType == _minStrategy.MainSymbolTrade);
                    if (!exists) {
                        if (difvalue <= _minStrategy.MinValue) {
                            //如果差值大于策略最大值 则开仓
                            //主品种
                            var detail = new OrderDetailInfo();
                            detail.DiffValue = difvalue;
                            detail.StrategyType = StrategyTypeEnum.Reduce;
                            detail.StartTime = DateTime.Now;
                            var mainTradeOperation = ExecuteMarketOrder(_minStrategy.MainSymbolTrade, Symbol.Name, _minStrategy.PositionSet.MainPositionSize);
                            var slaveTradeOperation = ExecuteMarketOrder(_minStrategy.SlaveSymbolTrade, SlaveSymbol, _minStrategy.PositionSet.SlavePositionSize);
                            if (mainTradeOperation.IsSuccessful && slaveTradeOperation.IsSuccessful) {
                                Dicts.Add(difvalue, detail);
                            }
                        }
                    }
                }

                //看加仓策略
                if (hedgeStrategy.AddPositionStrategy.ExpandAddPosition.IsActive) {
                    //加仓策略
                    if (Dicts.Where(x => x.Value.StrategyType == StrategyTypeEnum.Expand).Any()) {
                        //存在差值扩大对冲的订单
                        var _last = Dicts.Last();
                        var diff = (difvalue - _last.Value.DiffValue);
                        if (diff >= hedgeStrategy.AddPositionStrategy.ExpandAddPosition.ExpandValue) {
                            //则加仓
                            switch (hedgeStrategy.AddPositionStrategy.ExpandAddPosition.AddPosition.AddPositionType) {
                                case AddPositionTypeEnum.LastOrder:
                                    //最后一单、

                                    {
                                        var volumeLot = _last.Value.MainTradeTradeResult.Position.VolumeInUnits;
                                        var lot = volumeLot * hedgeStrategy.AddPositionStrategy.ExpandAddPosition.AddPosition.FirstOrLastMultipleValue;

                                        var detail = new OrderDetailInfo();
                                        detail.DiffValue = difvalue;
                                        detail.StrategyType = StrategyTypeEnum.Expand;
                                        detail.StartTime = DateTime.Now;
                                        var success = true;
                                        var mainTradeOperation = ExecuteMarketOrderAsync(hedgeStrategy.OpenConditionStrategy.MaxStrategy.MainSymbolTrade,
                                            Symbol.Name,
                                          lot, (re) => {
                                              detail.MainTradeTradeResult = re;
                                              success &= re.IsSuccessful;
                                          });
                                        var slaveTradeOperation = ExecuteMarketOrderAsync(hedgeStrategy.OpenConditionStrategy.MaxStrategy.SlaveSymbolTrade,
                                            SlaveSymbol, lot, (re) => {
                                                detail.SlaveTradeTradeResult = re;
                                                success &= re.IsSuccessful;
                                            });
                                        if (success) {
                                            Dicts.Add(difvalue, detail);
                                        }
                                    }
                                    break;
                                case AddPositionTypeEnum.FirstOrder: {
                                        //第一单
                                        var _first = Dicts.FirstOrDefault();
                                        var volumeLot = _first.Value.MainTradeTradeResult.Position.VolumeInUnits;
                                        var lot = volumeLot * hedgeStrategy.AddPositionStrategy.ExpandAddPosition.AddPosition.FirstOrLastMultipleValue;

                                        var detail = new OrderDetailInfo();
                                        detail.DiffValue = difvalue;
                                        detail.StrategyType = StrategyTypeEnum.Expand;
                                        detail.StartTime = DateTime.Now;
                                        var success = true;
                                        var mainTradeOperation = ExecuteMarketOrderAsync(hedgeStrategy.OpenConditionStrategy.MaxStrategy.MainSymbolTrade,
                                            Symbol.Name,
                                          lot, (re) => {
                                              detail.MainTradeTradeResult = re;
                                              success &= re.IsSuccessful;
                                          });
                                        var slaveTradeOperation = ExecuteMarketOrderAsync(hedgeStrategy.OpenConditionStrategy.MaxStrategy.SlaveSymbolTrade,
                                            SlaveSymbol, lot, (re) => {
                                                detail.SlaveTradeTradeResult = re;
                                                success &= re.IsSuccessful;
                                            });
                                        if (success) {
                                            Dicts.Add(difvalue, detail);
                                        }
                                    }
                                    break;

                            }
                        }
                    }
                }
                if (hedgeStrategy.AddPositionStrategy.ExpandReducePosition.IsActive) {
                    //加仓策略
                    if (Dicts.Where(x => x.Value.StrategyType == StrategyTypeEnum.Reduce).Any()) {
                        //存在差值扩大对冲的订单
                        var _last = Dicts.Last();
                        var diff = (difvalue - _last.Value.DiffValue);
                        if (diff >= hedgeStrategy.AddPositionStrategy.ExpandReducePosition.ExpandValue) {
                            //则加仓
                            switch (hedgeStrategy.AddPositionStrategy.ExpandReducePosition.AddPosition.AddPositionType) {
                                case AddPositionTypeEnum.LastOrder:
                                    //最后一单、

                                    {
                                        var volumeLot = _last.Value.MainTradeTradeResult.Position.VolumeInUnits;
                                        var lot = volumeLot * hedgeStrategy.AddPositionStrategy.ExpandReducePosition.AddPosition.FirstOrLastMultipleValue;

                                        var detail = new OrderDetailInfo();
                                        detail.DiffValue = difvalue;
                                        detail.StrategyType = StrategyTypeEnum.Expand;
                                        detail.StartTime = DateTime.Now;
                                        var success = true;
                                        var mainTradeOperation = ExecuteMarketOrderAsync(hedgeStrategy.OpenConditionStrategy.MinStrategy.MainSymbolTrade,
                                            Symbol.Name,
                                          lot, (re) => {
                                              detail.MainTradeTradeResult = re;
                                              success &= re.IsSuccessful;
                                          });
                                        var slaveTradeOperation = ExecuteMarketOrderAsync(hedgeStrategy.OpenConditionStrategy.MinStrategy.SlaveSymbolTrade,
                                            SlaveSymbol, lot, (re) => {
                                                detail.SlaveTradeTradeResult = re;
                                                success &= re.IsSuccessful;
                                            });
                                        if (success) {
                                            Dicts.Add(difvalue, detail);
                                        }
                                    }
                                    break;
                                case AddPositionTypeEnum.FirstOrder: {
                                        //第一单
                                        var _first = Dicts.FirstOrDefault();
                                        var volumeLot = _first.Value.MainTradeTradeResult.Position.VolumeInUnits;
                                        var lot = volumeLot * hedgeStrategy.AddPositionStrategy.ExpandReducePosition.AddPosition.FirstOrLastMultipleValue;

                                        var detail = new OrderDetailInfo();
                                        detail.DiffValue = difvalue;
                                        detail.StrategyType = StrategyTypeEnum.Expand;
                                        detail.StartTime = DateTime.Now;
                                        var success = true;
                                        var mainTradeOperation = ExecuteMarketOrderAsync(hedgeStrategy.OpenConditionStrategy.MaxStrategy.MainSymbolTrade,
                                            Symbol.Name,
                                          lot, (re) => {
                                              detail.MainTradeTradeResult = re;
                                              success &= re.IsSuccessful;
                                          });
                                        var slaveTradeOperation = ExecuteMarketOrderAsync(hedgeStrategy.OpenConditionStrategy.MaxStrategy.SlaveSymbolTrade,
                                            SlaveSymbol, lot, (re) => {
                                                detail.SlaveTradeTradeResult = re;
                                                success &= re.IsSuccessful;
                                            });
                                        if (success) {
                                            Dicts.Add(difvalue, detail);
                                        }
                                    }
                                    break;

                            }
                        }
                    }
                }
            }
        }


        public double GetDoubleSymbolBidDIFValue() {
            var slaveSymbol = Symbols.GetSymbol(SlaveSymbol);
            var diffValue = (Symbol.Bid - slaveSymbol.Bid);
            var res = Math.Abs(diffValue);
            return res;
        }

    }



    public class OrderDetailInfo {
        /// <summary>
        /// 时间
        /// </summary>
        public DateTime StartTime { get; set; }
        /// <summary>
        /// Info信息
        /// </summary>
        public string? Info { get; set; }

        public StrategyTypeEnum StrategyType { get; set; }
        /// <summary>
        /// 差值
        /// </summary>
        public double DiffValue { get; set; }

        public TradeResult? MainTradeTradeResult { get; set; }

        public TradeResult? SlaveTradeTradeResult { get; set; }




    }

    public enum StrategyTypeEnum {
        Expand,

        Reduce
    }


}
