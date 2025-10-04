using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PercentHedgeApp.Enums
{
    public enum HedgeType
    {

        /// <summary>
        /// 高于最大百分比
        /// </summary>
        UpperMaxPercent,


        /// <summary>
        /// 低于最小百分比
        /// </summary>
        UnderMinPercent
    }


    public enum ProfitTakeTypeEnum
    {

        [Description("点数")]
        Point,



        [Description("金额")]
        Money

    }
}
