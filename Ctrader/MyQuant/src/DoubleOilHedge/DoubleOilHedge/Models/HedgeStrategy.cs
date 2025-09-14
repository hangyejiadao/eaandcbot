using System.ComponentModel;

using cAlgo.API;

namespace DoubleOilHedge.Models {
    public class HedgeStrategy {


        /// <summary>
        /// 
        /// </summary>
        /// <param name="addPositionStrategy"></param>
        /// <exception cref="ArgumentNullException"></exception>
        public HedgeStrategy() {
            AddPositionStrategy = new AddPositionStrategy() { };
            OpenConditionStrategy = new OpenConditionStrategy() { };
        }

        /// <summary>
        /// 开仓条件
        /// </summary>
        public OpenConditionStrategy OpenConditionStrategy { get; set; } = new();


        /// <summary>
        /// 差价减少加仓
        /// </summary>
        public AddPositionStrategy AddPositionStrategy { get; set; } = new();
    }

    public class AddPositionStrategy {

        /// <summary>
        /// 扩大加仓
        /// </summary>
        public ExpandAddPosition ExpandAddPosition { get; set; } = new();


        /// <summary>
        /// 差价减少加仓
        /// </summary>
        public ExpandReducePosition ExpandReducePosition { get; set; } = new();


    }



    public class ExpandAddPosition {
        /// <summary>
        /// 基准值
        /// </summary>
        public double BaseValue { get; set; }


        /// <summary>
        /// 增加值
        /// </summary>
        public double ExpandValue { get; set; }

        /// <summary>
        /// 主品种交易方式
        /// </summary>
        public TradeType MainTradeType { get; set; }

        /// <summary>
        /// 从品种交易方式
        /// </summary>
        public TradeType SlaveTradeType { get; set; }


        /// <summary>
        /// 最大手数
        /// </summary>
        public float MaxLot { get; set; }



        /// <summary>
        /// 最大层数
        /// </summary>
        public float MaxLayer { get; set; }

        /// <summary>
        /// 加仓参数
        /// </summary>
        public AddPositionModel AddPosition { get; set; } = new();

        public bool IsActive { get; set; }

    }

    public class ExpandReducePosition {
        /// <summary>
        /// 基准值
        /// </summary>
        public double BaseValue { get; set; }


        /// <summary>
        /// 增加此值加仓一层
        /// </summary>
        public double ExpandValue { get; set; }

        /// <summary>
        /// 主品种交易方式
        /// </summary>
        public TradeType MainTradeType { get; set; }

        /// <summary>
        /// 从品种交易方式
        /// </summary>
        public TradeType SlaveTradeType { get; set; }


        /// <summary>
        /// 最大手数
        /// </summary>
        public float MaxLot { get; set; }



        /// <summary>
        /// 最大层数
        /// </summary>
        public int MaxLayer { get; set; }

        /// <summary>
        /// 加仓参数
        /// </summary>
        public AddPositionModel AddPosition { get; set; } = new();

        /// <summary>
        /// 激活状态
        /// </summary>
        public bool IsActive { get; set; }

    }
    public class AddPositionModel {
        public AddPositionTypeEnum AddPositionType { get; set; }

        /// <summary>
        /// 首单倍数或者末单倍数
        /// </summary>
        public double FirstOrLastMultipleValue { get; set; }



        /// <summary>
        /// 自定义手数
        /// </summary>
        public float[] CustomizeLots { get; set; } = new float[50];
    }


    public enum AddPositionTypeEnum {
        /// <summary>
        /// 首单倍数
        /// </summary>
        [Description("首单倍数")]
        FirstOrder,

        /// <summary>
        /// 末单倍数
        /// </summary>
        [Description("末单倍数")]
        LastOrder,


        /// <summary>
        /// 自定义手数
        /// </summary>
        [Description("自定义倍数")]
        CustomizeLot
    }




    public class OpenConditionStrategy {
        public MaxStrategy MaxStrategy { get; set; } = new();
        public MinStrategy MinStrategy { get; set; } = new();




    }


    public class PositionSet {

        /// <summary>
        /// 主品种仓位
        /// </summary>
        public float MainPositionSize { get; set; }



        /// <summary>
        /// 从品种仓位
        /// </summary>
        public float SlavePositionSize { get; set; }

    }



    public class MaxStrategy {
        public bool IsActive { get; set; } = false;

        public double MaxValue { get; set; }


        public TradeType MainSymbolTrade { get; set; }


        public TradeType SlaveSymbolTrade { get; set; }

        /// <summary>
        /// 仓位设置
        /// </summary>
        public PositionSet PositionSet { get; set; } = new();

    }


    public class MinStrategy {
        public bool IsActive { get; set; } = false;

        public double MinValue { get; set; }


        public TradeType MainSymbolTrade { get; set; }


        public TradeType SlaveSymbolTrade { get; set; }

        /// <summary>
        /// 仓位设置
        /// </summary>
        public PositionSet PositionSet { get; set; } = new();

    }




}
