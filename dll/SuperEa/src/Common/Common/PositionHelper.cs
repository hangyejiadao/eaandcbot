using Common.Entities;
using Common.Helper;
using Helper;
using MtApi5;
using Newtonsoft.Json;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Common
{

    public class PositionHelper
    {

        private ConcurrentDictionary<string, SymbolInfo> mSymbolInfos = new ConcurrentDictionary<string, SymbolInfo>();
        private ConcurrentBag<Position> positions = new ConcurrentBag<Position>();
        private ConcurrentDictionary<string, Position> positionTree = new ConcurrentDictionary<string, Position>();
        private ConcurrentBag<OrderInfo> GuaPositions = new ConcurrentBag<OrderInfo>();
        private const string From = "from:";
        private LogHelper _log;


        public void SetLogHelper(LogHelper log)
        {
            _log = log;
        }


        public void AddPosition(Position position)
        {
            positions.Add(position);
            //判断是不是加仓订单 
        }




        public void AddSymbol(string key, string sumLot, double ask, double bid, double point)
        {
            var exists = mSymbolInfos.ContainsKey(key);
            if (exists)
            {
                mSymbolInfos[key] = new SymbolInfo()
                {
                    AskPrice = ask,
                    BidPrice = bid,
                    Point = point
                };
            }
            else
            {
                mSymbolInfos.TryAdd(key, new SymbolInfo()
                {
                    BidPrice = bid,
                    AskPrice = ask,
                    Point = point
                });
            }
        }




        public void Clear()
        {
            mSymbolInfos.Clear();
            positions = new ConcurrentBag<Position> { };
            positionTree.Clear();
            GuaPositions = new ConcurrentBag<OrderInfo>();
        }






        public string AddPositonExecute(StrategySummary data, int maxPositionSumPercent, AccoutInfo mAccount)
        {
            if (data.AddPositionAgainstTrend.IsActive)
            {
                var addPositions = positions.Where(x => x.Comment.StartsWith(From));
                var sourcePosition = positions.Where(x => !x.Comment.StartsWith(From));
                var datas = sourcePosition.GroupBy(x => x.Key);
                var result = new List<AddPositionResult>();
                foreach (var item in datas)
                {
                    if (!positionTree.ContainsKey(item.Key))
                    {
                        var firstItem = item.OrderBy(x => x.Time).FirstOrDefault();
                        var leftItems = item.Skip(1);
                        firstItem.Children.AddRange(leftItems);
                        var addPositionsDatas = addPositions.Where(x => x.Key == item.Key);
                        firstItem.Children.AddRange(addPositionsDatas);

                        var orderTypes = new List<ENUM_ORDER_TYPE>();
                        if (firstItem.PostionType == ENUM_POSITION_TYPE.POSITION_TYPE_BUY)
                        {
                            orderTypes = new List<ENUM_ORDER_TYPE>() {
                             ENUM_ORDER_TYPE.ORDER_TYPE_BUY,
                             ENUM_ORDER_TYPE.ORDER_TYPE_BUY_LIMIT,
                             ENUM_ORDER_TYPE.ORDER_TYPE_BUY_STOP,
                             ENUM_ORDER_TYPE.ORDER_TYPE_BUY_STOP_LIMIT
                            };
                        }
                        else if (firstItem.PostionType == ENUM_POSITION_TYPE.POSITION_TYPE_SELL)
                        {
                            orderTypes = new List<ENUM_ORDER_TYPE>() {
                             ENUM_ORDER_TYPE.ORDER_TYPE_SELL,
                             ENUM_ORDER_TYPE.ORDER_TYPE_SELL_LIMIT,
                             ENUM_ORDER_TYPE.ORDER_TYPE_SELL_STOP,
                             ENUM_ORDER_TYPE.ORDER_TYPE_SELL_STOP_LIMIT
                            };
                        }
                        var guaDatas = GuaPositions.Where(x => x.Symbol == firstItem.Symbol).Where(x => orderTypes.Contains(x.OrderType));
                        firstItem.GuaOrders = guaDatas.ToList();
                        //mInput.maxPositionSumPercent
                        //    account.Account
                        var maxLotSum = UtilHelper.GetLot(maxPositionSumPercent, mAccount.Account) - firstItem.Children.Sum(x => x.Volume) - firstItem.GuaOrders.Sum(x => x.Volume) - firstItem.Volume;


                        var everyLot = StrategyHelper.GetEveryOrderOrPositionLot(data.PositionSet, mAccount);
                        //暂时加仓跟设置仓位都一致
                        var addPositionCount = maxLotSum / everyLot;
                        if (addPositionCount > data.AddPositionAgainstTrend.MaxAddPositionCount)
                        {
                            addPositionCount = data.AddPositionAgainstTrend.MaxAddPositionCount;
                        }
                        //MessageBox.Show(addPositionCount.ToString());
                        var addPositionCollections = new List<long>();
                        for (int i = 0; i < addPositionCount; i++)
                        {
                            var tmp = data.AddPositionAgainstTrend.StartPoint + data.AddPositionAgainstTrend.AddPositionInterval * i;
                            //校验是否已经存在于加仓的单子中 
                            if (!firstItem.Exists(tmp))
                            {
                                addPositionCollections.Add(tmp);
                            }
                        }
                        var addPositionResultItem = new AddPositionResult()
                        {
                            AddPositionPoints = addPositionCollections.ToList(),
                            Identity = firstItem.Identifier,
                            Index = firstItem.Index,
                            Volume = everyLot
                        };
                        result.Add(addPositionResultItem);
                    }
                }
                var tm = JsonConvert.SerializeObject(result);
                return tm;
            }
            return "";
        }


        public string SetTpOrSl()
        {
            //则设置止损止盈  
            var addPositions = positions.Where(x => (x.Comment ?? "").StartsWith(From));
            var sourcePosition = positions.Where(x => !(x.Comment ?? "").StartsWith(From));
            var datas = sourcePosition.GroupBy(x => x.Key);
            var result = new List<PositionSetSlOrTp>();
#if DEBUG
            var test = JsonConvert.SerializeObject(datas);
            _log?.Error(test);
#endif

            foreach (var item in datas)
            {
                if (!positionTree.ContainsKey(item.Key))
                {
                    var firstItem = item.OrderBy(x => x.Time).FirstOrDefault();
                    var leftItems = item.Skip(1);
                    if (firstItem.Children == null)
                    {
                        firstItem.Children = new List<Position>();

                    }
                    if (leftItems?.Any() ?? false)
                    {
                        firstItem.Children.AddRange(leftItems);
                    }

                    var addPositionsDatas = addPositions.Where(x => x.Key == item.Key);
                    if (addPositionsDatas?.Any() ?? false)
                    {
                        firstItem.Children.AddRange(addPositionsDatas);
                    }
                    //先判断key是否需要设置止损

                    if (firstItem.Sl == 0 || firstItem.Tp == 0)
                    {

                        var setItem = new PositionSetSlOrTp()
                        {
                            Identifier = firstItem.Identifier,
                            Index = firstItem.Index,
                            ChildrenIndexs = new List<int>()
                        };

                        if (firstItem.Children.Any(x => x.Sl == 0) || firstItem.Children.Any(x => x.Tp == 0))
                        {
                            var needEditChildren = firstItem.Children.Where(x => x.Sl == 0 || x.Tp == 0);
                            setItem.ChildrenIndexs = needEditChildren.Select(x => x.Index).ToList();
                        }
                        result.Add(setItem);
                    }
                    else
                    {
                        if (firstItem.Children.Any(x => x.Sl == 0) || firstItem.Children.Any(x => x.Tp == 0))
                        {

                            var setItem = new PositionSetSlOrTp()
                            {
                                Identifier = firstItem.Identifier,
                                Index = firstItem.Index,
                                ChildrenIndexs = new List<int>()
                            };
                            var needEditChildren = firstItem.Children.Where(x => x.Sl == 0 || x.Tp == 0);
                            setItem.ChildrenIndexs = needEditChildren.Select(x => x.Index).ToList();
                            result.Add(setItem);
                        }
                    }

                }

                var json = JsonConvert.SerializeObject(result);
                return json;
            }
            return "";
        }

        public void Handle(double maxAccount)
        {
            foreach (var item in mSymbolInfos.Keys)
            {
                string[] datas = item.Split('|');
                string symbol = datas[0];
                string symbolType = datas[1];
                ENUM_POSITION_TYPE type;
                if (symbolType == "buy")
                {
                    type = ENUM_POSITION_TYPE.POSITION_TYPE_BUY;
                }
                else
                {
                    type = ENUM_POSITION_TYPE.POSITION_TYPE_SELL;
                }
                var orders = positions.Where(x => x.Symbol == symbol && x.PostionType == type).OrderByDescending(x => x.Time);
            }
        }

        public void AddOrder(OrderInfo or)
        {

            GuaPositions.Add(or);
        }


    }
}
