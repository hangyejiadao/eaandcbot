using cAlgo.API;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HedgeMartin
{
    public class MaInputParameter
    {

        #region 均线参数设置

      
        public int FastPeriod { get; set; }

      
        public int MediumPeriod { get; set; }
   
        public int SlowPeriod { get; set; }
 
        public MovingAverageType MAType { get; set; }

   
        public bool CheckSlope { get; set; }

   
        public int SlopePeriods { get; set; }

   
        public bool CloseOnReverse { get; set; }

 
        public double LotSize { get; set; }

        
        public double TakeProfitPips { get; set; }
 
        public double StopLossPips { get; set; }

     
        public string Label { get; set; }

        #endregion
    }
}
