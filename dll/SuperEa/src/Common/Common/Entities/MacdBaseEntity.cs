using MtApi5;

namespace Common.Entities
{
    public class MacdBaseEntity
    {

        public int Fast_EMA_PERIOD { get; set; } = 12;
        public int SLOW_EMA_PERIOD { get; set; } = 26;

        public int MACD_SMA { get; set; } = 9;

        public ENUM_APPLIED_PRICE Applied_Price { get; set; } = ENUM_APPLIED_PRICE.PRICE_CLOSE;


        public ENUM_TIMEFRAMES Time { get; set; } = ENUM_TIMEFRAMES.PERIOD_H1;
    }
}
