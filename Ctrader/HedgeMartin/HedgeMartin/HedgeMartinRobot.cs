using cAlgo.API;
namespace HedgeMartin
{
    using System;
    using System.Linq;
    using cAlgo.API;
    using cAlgo.API.Requests;
    using cAlgo.API.Internals;
    using cAlgo.Indicators;
    using System.Diagnostics;
    using System.Threading.Tasks;

    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class HedgeMartinRobot : Robot
    {
        [Parameter("距离(pips)", Group = "Strategy", DefaultValue = 500)]
        public double DistancePips { get; set; }

        [Parameter("Move Trigger (pips)", Group = "Strategy", DefaultValue = 5)]
        public double MoveTriggerPips { get; set; }

        [Parameter("Trade Quantity (Lots)", Group = "Risk", DefaultValue = 0.01)]
        public double Quantity { get; set; }

        [Parameter("Stop Loss (pips)", Group = "Risk", DefaultValue = 30)]
        public double StopLossPips { get; set; }

        [Parameter("Take Profit (pips)", Group = "Risk", DefaultValue = 60)]
        public double TakeProfitPips { get; set; }

        private string orderLabel = "MovingOrder_";
        private double distance;
        private double moveTrigger;


        protected override void OnStart()
        {
            var result = System.Diagnostics.Debugger.Launch();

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

            // Find our existing pend ing order
            var pendingOrder = PendingOrders.FirstOrDefault(order => order.Label == orderLabel);

            if (pendingOrder == null)
            {
                // If no order found, place a new one
                PlaceInitialOrder();
                return;
            }
            // Calculate the desired new price based on current market
            double newTargetPrice = CalculateNewOrderPrice(pendingOrder.TradeType);
            double currentOrderPrice = pendingOrder.TargetPrice;

            // Check if we need to move the order
            // if (ShouldMoveOrder(pendingOrder.TradeType, currentOrderPrice, newTargetPrice))
            {
                ModifyPendingOrder(pendingOrder, newTargetPrice);
            }


           

        }


     

        private void PlaceInitialOrder()
        {
            // Determine initial order direction and price

            {
                TradeType tradeType = TradeType.Buy;
                double targetPrice = Symbol.Bid -distance;

                var result = PlaceStopLimitOrder(tradeType, Symbol.Name, 1, targetPrice, orderLabel);

                if (!(result?.IsSuccessful??false))
                    Print("Failed to place initial order: " + result?.Error ?? "");

            }
            {

            }
        }

        


        private double CalculateNewOrderPrice(TradeType tradeType)
        {
            // Calculate new price based on current market
            double newDistance = Symbol.PipSize * DistancePips;

            if (tradeType == TradeType.Buy)
                return Symbol.Bid - newDistance;
            else
                return Symbol.Ask + newDistance;
        }
 


    }
}
