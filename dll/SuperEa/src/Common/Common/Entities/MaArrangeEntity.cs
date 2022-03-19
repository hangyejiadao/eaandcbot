using MtApi5;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Entities
{
    public class MaArrangeEntity
    {
        public bool IsActive { get; set; }

        public int ShortMaPeriod { get; set; }


        public int MiddleMaPeriod { get; set; }


        public int LongMaPeriod { get; set; }




        public int MaShift { get; set; }


        public ENUM_TIMEFRAMES Time { get; set; }



        public ENUM_MA_METHOD MaMethod { get; set; }


        public ENUM_APPLIED_PRICE AppliedPrice { get; set; }
    }
}
