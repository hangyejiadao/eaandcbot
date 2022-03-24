using MtApi5;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Entities
{
    /// <summary>
    /// 均线交叉实体
    /// </summary>
    public class MaCrossEntity
    {


        public bool IsActive { get; set; } = false;


        public int ShortMaPeriod { get; set; }



        public int LongMaPeriod { get; set; }



        public int MaShift { get; set; }


        public ENUM_TIMEFRAMES Time { get; set; }



        public  ENUM_MA_METHOD MaMethod { get; set; }


        public ENUM_APPLIED_PRICE AppliedPrice { get; set; } = ENUM_APPLIED_PRICE.PRICE_CLOSE;


        //     ENUM_TIMEFRAMES period,            // 周期 
        //int ma_period,         // 平均周期 
        //int ma_shift,          // 平移 
        //ENUM_MA_METHOD       ma_method,         // 平滑类型 
        //ENUM_APPLIED_PRICE applied_price      // 价格或者处理程序类型 


    }
}
