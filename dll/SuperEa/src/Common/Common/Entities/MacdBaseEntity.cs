using MtApi5;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Entities
{
    public class MacdBaseEntity
    {
        /*
         string              symbol,              // 交易品种名称 
   ENUM_TIMEFRAMES     period,              // 周期 
   int                 fast_ema_period,     // 快速移动平均数周期 
   int                 slow_ema_period,     // 慢速移动平均数周期 
   int                 signal_period,       // 不同点的平均周期 
   ENUM_APPLIED_PRICE  applied_price        // 价格或者处理器的类型          
         */


       


        public int Fast_EMA_PERIOD { get; set; }


        public int SLOW_EMA_PERIOD { get; set; }

        public int MACD_SMA { get; set; }

        public  ENUM_APPLIED_PRICE Applied_Price { get; set; }


        public ENUM_TIMEFRAMES Time { get; set; } = ENUM_TIMEFRAMES.PERIOD_H1;
    }
}
