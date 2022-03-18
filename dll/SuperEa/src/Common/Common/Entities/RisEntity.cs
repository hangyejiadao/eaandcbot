using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using MtApi5;

namespace Common.Entities {
    public class RsiBaseEntity {

        /// <summary>
        ///平均周期
        /// </summary>
        public int Period { get; set; }
        /// <summary>
        /// 时间周期
        /// </summary>
        public ENUM_TIMEFRAMES TimePeriod { get; set; }
        /// <summary>
        /// 价格或者处理器类型 
        /// </summary>
        public ENUM_APPLIED_PRICE Applied_Price { get; set; }

    }



    public class RsiOverBuyOverSellEntity : RsiBaseEntity {
        /// <summary>
        /// 超买超卖
        /// </summary>
        public bool IsOverBuyOverSell { get; set; }

        /// <summary>
        /// 超卖值
        /// </summary>
        public int OverSellValue { get; set; }


        /// <summary>
        /// 超买值
        /// </summary>
        public int OverBuyValue { get; set; }
    }




    public class RsiBreakEntity : RsiBaseEntity {
        /// <summary>
        /// 超买超卖
        /// </summary>
        public bool IsRsiBreak { get; set; }

        /// <summary>
        /// Buy
        /// </summary>

        public int BreakBuyValue { get; set; }


        /// <summary>
        /// sell
        /// </summary>
        public int BreakSellValue { get; set; }
    }


}
