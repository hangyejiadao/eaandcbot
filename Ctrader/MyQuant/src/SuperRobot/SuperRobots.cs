using cAlgo.API;


namespace SuperRobot
{

    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class SuperRobot : Robot
    {

        public int Magic = 1; //魔术码
        #region MyRegion
        /// <summary>
        /// 可以开仓的分钟数
        /// </summary>
        [Parameter("可以开仓的分钟数,逗号隔开", DefaultValue = "0,1,2,3,4,5,6,7,8,9,10", Group = "订单监控")]
        public string CanOpenOrderMinutes = "0,1,2,3,4,5,6,7,8,9,10"; //可以开仓的分钟数 

        [Parameter("检查是否是手工单", DefaultValue = true, Group = "订单监控")]
        public bool IsCheckOrderSource { get; set; } //检查是否是手工单

        [Parameter("每隔多长时间报价", DefaultValue = true, Group = "订单监控")]
        public bool IsCheckPrice { get; set; } //每隔多长时间报价

        [Parameter("每隔多长时间报价", DefaultValue = "", Group = "订单监控")]
        public string Minutes { get; set; } //每小时多少分钟开始通知价格 逗号隔开 
        /// <summary>
        /// 是否通知盈利或者亏损
        /// </summary>
        [Parameter("通知api Url地址", DefaultValue = "", Group = "订单监控")]
        public string hookUrl { get; set; } //通知api Url地址 
        /// <summary>
        /// 是否通知盈利或者亏损
        /// </summary>
        [Parameter("每隔多长时间报价", DefaultValue = true, Group = "订单监控")]
        public bool IsNotifyProfitAndLoss { get; set; } //是否通知盈利或者亏损

        /// <summary>
        /// 盈利多少个点开始通知
        /// </summary>
        [Parameter("盈利多少个点开始通知", DefaultValue = 800, Group = "订单监控")]
        public string Profit { get; set; } //波动多少个点开始通知 逗号隔开
        /// <summary>
        /// 损失多少个点开始通知
        /// </summary>
        [Parameter("损失多少个点开始通知", DefaultValue = 800, Group = "订单监控")]
        public string LossPoint { get; set; } //损失多少个点开始通知 逗号隔开
        #endregion

        #region 指标

        [Parameter("Rsi周期", DefaultValue = 14, Group = "指标统计")]
        public int rsiPeriod { get; set; } //Rsi周期
                                           //public ENUM_APPLIED_PRICE rsiAppliedPrice = PRICE_CLOSE; //rsi Apply Price
        [Parameter("macdFast", DefaultValue = 12, Group = "指标统计")]
        public int macdFast { get; set; }
        [Parameter("macdSlow", DefaultValue = 26, Group = "指标统计")]
        public int macdSlow { get; set; }
        [Parameter("macdSMA", DefaultValue = 9, Group = "指标统计")]
        public int macdSMA { get; set; }
        //public ENUM_APPLIED_PRICE macdAppluPrice = PRICE_CLOSE;
        [Parameter("短周期均线", DefaultValue = 20, Group = "指标统计")]
        public int shortMa { get; set; } //短周期均线
        [Parameter("中周期均线", DefaultValue = 40, Group = "指标统计")]
        public int middleMa { get; set; } //中周期均线
        [Parameter("长周期均线", DefaultValue = 60, Group = "指标统计")]
        public int longMa { get; set; } //长周期均线
        [Parameter("均线排列Shift", DefaultValue = 0, Group = "指标统计")]
        public int maArrageShift { get; set; }
        //均线排列Shift
        //public ENUM_MA_METHOD maArragemethod = MODE_SMA;
        //public ENUM_APPLIED_PRICE maArrangeApplyPrice = PRICE_CLOSE; //均线排列应用
        [Parameter("短周期均线交叉周期", DefaultValue = 20, Group = "指标统计")]
        public int shortMaCross = 20; //短周期均线交叉周期
        [Parameter("长周期均线交叉周期", DefaultValue = 40, Group = "指标统计")]
        public int longMaCross = 40; //长周期均线交叉周期
        [Parameter("均线交叉Shift", DefaultValue = 0, Group = "指标统计")]
        public int maCrossShift = 0; //均线交叉Shift;
        #endregion

        #region 风险控制

        [Parameter("检查订单是否重仓", DefaultValue = true, Group = "风险控制")]
        public bool IsCheckHeavilyOrder { get; set; }  //检查订单是否重仓 

        /// <summary>
        /// 每个订单最大仓位百分比
        /// </summary>
        [Parameter("每个订单最大仓位百分比", DefaultValue = 10, Group = "风险控制")]
        public int OrderItemMaxPosition { get; set; }
        [Parameter("如果没有止损止盈自动加上止损止盈", DefaultValue = true, Group = "风险控制")]
        public bool IsAutoAddSl { get; set; } //如果没有止损止盈自动加上止损止盈
        [Parameter("自动设置止损点数", DefaultValue = 1500, Group = "风险控制")]
        public int AutoSlPoint { get; set; } //自动设置止损点数 
        [Parameter("限制止损", DefaultValue = true, Group = "风险控制")]
        public bool IsLimitSl { get; set; } //限制止损(最大止损不能超过1500点)

        [Parameter("止损点数", DefaultValue = 1500, Group = "风险控制")]
        public int MaxSlPoint { get; set; } //止损点数

        [Parameter("是否限制总仓位", DefaultValue = true, Group = "风险控制")]
        public bool isLimitPositionSum { get; set; } //是否限制总仓位

        [Parameter("最大仓位百分比", DefaultValue = 10, Group = "风险控制")]
        public int maxPositionSumPercent { get; set; } //最大仓位百分比


        [Parameter("没有设置止盈是否自动设置止盈", DefaultValue = true, Group = "风险控制")]
        public bool isAutoSetTp { get; set; } //没有设置止盈是否自动设置止盈

        [Parameter("止盈点数", DefaultValue = 1000, Group = "风险控制")]
        public int AutoTpPoint { get; set; } //止盈点数
        #endregion



        protected override void OnTimer()
        {
            base.OnTimer();
        }


        protected override double GetFitness(GetFitnessArgs args)
        {
            return base.GetFitness(args);
        }
        protected override void OnError(Error error)
        {
            base.OnError(error);
        }






        protected override void OnStart()
        {
            System.Diagnostics.Debugger.Launch();
            var bars = MarketData.GetBars(TimeFrame.Hour4);
            var dats = bars.OrderByDescending(x => x.OpenTime).ToList();


            var ddd = dats[^1];


            // InteractionHelper.RunAutoDialog();
            Positions.Closed += (e) =>
            {
                Print("Close");

            };

            Positions.Modified += (e) =>
            {
                Print("Modify");
                //OrderMonitoring();
            };

            Positions.Opened += (e) =>
            {
                Print("Opened");
                OrderMonitoring();
            };
            OrderMonitoring();
            base.OnStart();
        }
        protected override void OnTick()
        {
            MarketData.GetBarsAsync(TimeFrame.Hour4, x =>
            {
                var bars = x.ToList().OrderByDescending(x => x.OpenTime);

                Console.Write(123);
            });

            //var strategyes = InteractionHelper.GetStrategys();
            //foreach (Strategy stragy in strategyes)
            //{
            //    if (stragy.IsActive)
            //    {
            //        //如果启用

            //    }
            //    else
            //    {
            //        //如果不启用  
            //    }
            //}
            base.OnTick();
        }


        #region 风险控制
        private void OrderMonitoring()
        {
            if (IsCheckHeavilyOrder)
            {
                //是否检查订单重仓
#if DEBUG
                var balance = Account.Balance;
#endif
                //每单最大仓位
                var OrderItemMaxPositionVolumn = Account.Balance * 10f / 1000f;
                var maxSumLot = Account.Balance * maxPositionSumPercent * 0.001f;

                var overPositionOrders = Positions.Where(x => x.VolumeInUnits > OrderItemMaxPositionVolumn);
                foreach (var item in overPositionOrders)
                {
                    var reduce = item.VolumeInUnits - OrderItemMaxPositionVolumn;
                    if (reduce > 0)
                    {
                        int result = (int)OrderItemMaxPositionVolumn;
                        //await ExecuteMarketOrderAsync(TradeType.Sell,item.SymbolName,,);
                        ModifyPosition(item, result);
                        //await ExecuteMarketOrderAsync(TradeType.)
                    }
                }
                var positionsGroup = Positions.GroupBy(x => x.SymbolName);
                foreach (var item in positionsGroup)
                {
                    var groupDatas = item.ToList().GroupBy(x => x.TradeType);
                    foreach (var SymbolItem in groupDatas)
                    {
                        var sumVolumns = SymbolItem.Sum(x => x.VolumeInUnits);
                        if (sumVolumns > maxSumLot)
                        {
                            //重仓了
                            //此时要开始减仓  从最后开仓的单子开始平仓
                            var needReduce = sumVolumns - maxSumLot;
                            var res = SymbolItem.OrderByDescending(x => x.EntryTime).ToList();
                            int index = SymbolItem.Count() - 1;
                            while (needReduce > 0 && index >= 0)
                            {
                                var current = res[index];
                                if (needReduce > current.VolumeInUnits)
                                {
                                    //如果大于
                                    needReduce -= current.VolumeInUnits;
                                    ClosePosition(current);
                                    index--;
                                }
                                else
                                {
                                    //如果小于等于
                                    var leftVolume = current.VolumeInUnits - needReduce;
                                    ModifyPositionAsync(current, (int)leftVolume);
                                    index--;
                                    needReduce = 0;
                                }
                            }
                        }
                    }
                }
            }
        }
        #endregion

    }
}