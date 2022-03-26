using System.Collections;
using System.Collections.Generic;

using Common.Share.Model.Enums;

namespace Common.Entities {
    public class Data {

        public Data() {
            RsiOverEntity = new RsiOverBuyOverSellEntity();
            RsiBreakEntity = new RsiBreakEntity();
        }

        /// <summary>
        /// 是否开多单
        /// </summary>
        public bool IsOpenBuy { get; set; } = false;



        /// <summary>
        /// 是否开空单
        /// </summary>
        public bool IsOpenSell { get; set; } = false;



        /// <summary>
        /// 是否关闭多单
        /// </summary>
        public bool IsCloseBuy { get; set; } = false;


        /// <summary>
        /// 是否关闭空单
        /// </summary>
        public bool IsCloseSell { get; set; } = false;






        /// <summary>
        /// 超买超卖
        /// </summary>
        public RsiOverBuyOverSellEntity RsiOverEntity { get; set; }



        /// <summary>
        /// Rsi突破开仓
        /// </summary>
        public RsiBreakEntity RsiBreakEntity { get; set; }


        public IList<MaArrangeEntity> MaArrangeEntity { get; set; } = new List<MaArrangeEntity>() { new Entities.MaArrangeEntity(), new Entities.MaArrangeEntity() };



        public IList<MaCrossEntity> MaCrossEntity { get; set; } = new List<MaCrossEntity>() { new Entities.MaCrossEntity(), new Entities.MaCrossEntity() };

        public IList<MacdCrossEnttiy> MacdCrossEntities = new List<MacdCrossEnttiy>() { new MacdCrossEnttiy(), new MacdCrossEnttiy() };
        public IList<MacdZeroEntity> MacdZeroEntities = new List<MacdZeroEntity>() { new MacdZeroEntity(), new MacdZeroEntity() };



        public PositionSetEntity PositionSet { get; set; } = new PositionSetEntity();


        public TradeFrequencyEnum TradeFrequency { get; set; } = TradeFrequencyEnum.Once;

        public int StopLossPoint { get; set; } = 800;
        public int ProfitPoint { get; set; } = 1500;
            


    }
}
