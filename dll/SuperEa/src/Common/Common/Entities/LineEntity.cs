
namespace Common.Entities
{




    /*
     #define  UpRealBreakBuyDec "上实破多单"
#define  DownRealBreakSellDec "下实破空单"
#define  UpVirtualBreakSellDec "上虚破空单"
#define  DownVirtualBreakBuyDec "下虚破多单"
#define  UpRealBeakTrendLineBuyDec "上实破趋势线多单"
#define  DownRealBreakTrendLineSellDec "下实破趋势线空单"
#define  UpVirtualBreakTrendLineSellDec "上虚破趋势线空单"
#define  DownVirtualBreakTrendLineBuyDec "下虚破趋势线多单"
     
     */


    public class LineEntity
    {




        /// <summary>
        /// 上实破多单
        /// </summary>
        public string UpBreakBuy { get; set; }

        /// <summary>
        /// 下实破空单
        /// </summary>
        public string DownBreakSell { get; set; }

        /// <summary>
        /// 上虚破空单
        /// </summary>
        public string UpVirtualBreakSell { get; set; }

        /// <summary>
        /// 下虚破多单
        /// </summary>
        public string DownVirtualBreakBuy { get; set; }


        /// <summary>
        /// 上虚破趋势线多单
        /// </summary>
        public string UpRealBeakTrendLineBuy { get; set; }

        /// <summary>
        /// 下实破趋势线空单
        /// </summary>
        public string DownRealBreakTrendLineSell { get; set; }

        /// <summary>
        /// 上虚破趋势线空单
        /// </summary>
        public string UpVirtualBreakTrendLineSell { get; set; }


        /// <summary>
        /// 下虚破趋势线多单
        /// </summary>
        public string DownVirtualBreakTrendLineBuy { get; set; }

    }

}
