using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Entities {
    public class IndicatorStaticData {

        public string Label { get; set; }


        /// <summary>
        /// 半小时图值
        /// </summary>
        public string ThirtyMinuteValue { get; set; }


        /// <summary>
        /// 是第一个
        /// </summary>
        public bool IsFirst { get; set; }


        /// <summary>
        /// 小时图值
        /// </summary>
        public string HourValue { get; set; }

        /// <summary>
        /// 是第二个
        /// </summary>
        public bool IsSecond { get; set; }


        /// <summary>
        /// 四小时
        /// </summary>
        public string FourHourValue { get; set; }

        /// <summary>
        /// 是第三个
        /// </summary>
        public bool IsThird { get; set; }

        /// <summary>
        ///
        /// </summary>
        public string DayValue { get; set; }



        public IList<bool> Bulls { get; set; }


        /// <summary>
        /// 是第四个
        /// </summary>
        public bool IsFourth { get; set; }

    }



    public class IndicatorStaticModel {
        public IList<IndicatorStaticData> datas { get; set; }
    }
}
