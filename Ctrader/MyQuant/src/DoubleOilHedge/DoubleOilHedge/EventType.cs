using cAlgo.API;

namespace DoubleOilHedge {
    public enum EventType {

        HedBuy = 1,


        HedSell = 2,


        CloseAll = 3,
    }
    public interface IEventType {
        public EventType EventType { get; set; }
    }

    public class EventParam : SendType, IEventType {
        public TradeType TradeType { get; set; }
        public float ManLot { get; set; }
        public EventType EventType { get; set; }
    }

    public interface SendType {
        public TradeType TradeType { get; set; }

        public float ManLot { get; set; }
    }
}
