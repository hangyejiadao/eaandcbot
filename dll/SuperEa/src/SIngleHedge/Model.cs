using System.ComponentModel;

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