namespace HedgeMartin
{
    using cAlgo.API;
    using cAlgo.API.Internals;
    using System.Linq;
    using System.Threading.Tasks;

    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class HedgeMartinRobot : Robot
    {
        [Parameter("距离(pips)", Group = "Strategy", DefaultValue = 2000)]
        public double DistancePips { get; set; }

        [Parameter("Move Trigger (pips)", Group = "Strategy", DefaultValue = 5)]
        public double MoveTriggerPips { get; set; }

        [Parameter("Trade Quantity (Lots)", Group = "Risk", DefaultValue = 0.01)]
        public double Quantity { get; set; }

        [Parameter("Stop Loss (pips)", Group = "Risk", DefaultValue = 30)]
        public double StopLossPips { get; set; }

        [Parameter("Take Profit (pips)", Group = "Risk", DefaultValue = 60)]
        public double TakeProfitPips { get; set; }


        private double distance;
        private double moveTrigger;

        #region 参数设置

        [Parameter("快线周期", DefaultValue = 10, Group = "均线设置", MinValue = 1)]
        public int FastPeriod { get; set; }

        [Parameter("中线周期", DefaultValue = 20, Group = "均线设置", MinValue = 1)]
        public int MediumPeriod { get; set; }

        [Parameter("慢线周期", DefaultValue = 50, Group = "均线设置", MinValue = 1)]
        public int SlowPeriod { get; set; }

        [Parameter("均线类型", DefaultValue = MovingAverageType.Simple, Group = "均线设置")]
        public MovingAverageType MAType { get; set; }

        [Parameter("检查均线斜率", DefaultValue = false, Group = "策略选项")]
        public bool CheckSlope { get; set; }

        [Parameter("斜率检查周期数", DefaultValue = 3, Group = "策略选项", MinValue = 2)]
        public int SlopePeriods { get; set; }

        [Parameter("反向信号时平仓", DefaultValue = true, Group = "策略选项")]
        public bool CloseOnReverse { get; set; }

        [Parameter("手数", DefaultValue = 0.01, Group = "风险管理", MinValue = 0.01)]
        public double LotSize { get; set; }



        [Parameter("订单标签", DefaultValue = "HedgeMartin", Group = "其他")]
        public string Label { get; set; }



        
        public float InitLot { get; set; }



        #endregion

        MAAlignmentStrategy mAAlignmentStrategy;

        protected override void OnStart()
        {

            var result = System.Diagnostics.Debugger.Launch();
            mAAlignmentStrategy = new MAAlignmentStrategy();
            mAAlignmentStrategy.SetInput(new MaInputParameter
            {
                FastPeriod = FastPeriod,
                MediumPeriod = MediumPeriod,
                SlowPeriod = SlowPeriod,
                MAType = MAType,
                CheckSlope = CheckSlope,
                SlopePeriods = SlopePeriods,
                CloseOnReverse = CloseOnReverse,
                LotSize = LotSize,
                Label = Label
            });
            mAAlignmentStrategy.OnStart(this);
            if (result is false)
            {
                Print("Debugger launch failed");
            }

            distance = Symbol.PipSize * DistancePips;


            // Place initial pending order
            PlaceInitialOrder();




        }

        protected override void OnTick()
        {


            var pendingOrder = PendingOrders.FirstOrDefault(order => order.Label == Label);

            if (pendingOrder == null)
            {

                PlaceInitialOrder();
                return;
            }

            double newTargetPrice = CalculateNewOrderPrice(pendingOrder.TradeType);
            double currentOrderPrice = pendingOrder.TargetPrice;


            {
                ModifyPendingOrder(pendingOrder, newTargetPrice);
            }




        }




        private void PlaceInitialOrder()
        {



            TradeType tradeType = TradeType.Buy;
            double targetPrice = Symbol.Bid - distance;

            var result = PlaceLimitOrder(tradeType, Symbol.Name, 1, targetPrice, label: Label);

            if (!(result?.IsSuccessful ?? false))
                Print("Failed to place initial order: " + result?.IsSuccessful ?? "false");



        }




        private double CalculateNewOrderPrice(TradeType tradeType)
        {

            double newDistance = Symbol.PipSize * DistancePips;

            if (tradeType == TradeType.Buy)
                return Symbol.Bid - newDistance;
            else
                return Symbol.Ask + newDistance;
        }



    }
}
