using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Share.Model.Enums
{
    public enum BtnEnum
    {
        /// <summary>
        /// 上破多单
        /// </summary>
        [Description("上实破多单")]
        UpRealBreakBuy=1,


        [Description("下实破空单")]
        DownRealBreakSell,



        [Description("上虚破空单")]
        UpVirtualBreakSell,



        [Description("下虚破多单")]
        DownVirtualBreakBuy,



        [Description("上实破多单")]
        UpRealBeakTrendLineBuy,


        /// <summary>
        /// 下实破空单
        /// </summary>
        [Description("下实破空单")]
        DownRealBreakTrendLineSell,



        [Description("上虚破空单")]
        UpVirtualBreakTrendLineSell,


        [Description("下虚破多单")]
        DownVirtualBreakTrendLineBuy




    }
}
