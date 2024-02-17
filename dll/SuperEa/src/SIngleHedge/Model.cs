using Microsoft.VisualBasic;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.Eventing.Reader;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace SIngleHedge
{
    public class Model
    {

        
        public OpenCondition Condition { get; set; }

        



         

    }


    public class OpenCondition
    {

        public bool IsBuyEnable { get; set; }

        public bool IsSellEnable { get; set; }

    }


    public class MacdCondition
    {
        public int Period { get; set; }





    }

    public class AddPositionHedgeModel
    {
        public AddPositionTypeEnum addPositionType { get; set; }
         
        
        
    }

    public enum AddPositionTypeEnum
    {
        [Description("指标")]
        Indicator,


        [Description("距离")]
        Distance,
        


        

    }
}