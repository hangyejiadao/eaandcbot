using MtApi5;

namespace Common.Entities
{
    public class MaArrangeEntity
    {
        public bool IsActive { get; set; } = false; 

        public int ShortMaPeriod { get; set; }


        public int MiddleMaPeriod { get; set; }


        public int LongMaPeriod { get; set; }




        public int MaShift { get; set; }


        public ENUM_TIMEFRAMES Time { get; set; }



        public ENUM_MA_METHOD MaMethod { get; set; }


        public ENUM_APPLIED_PRICE AppliedPrice { get; set; } = ENUM_APPLIED_PRICE.PRICE_CLOSE;
    }
}
