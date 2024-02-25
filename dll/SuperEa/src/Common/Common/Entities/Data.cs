using Common.Share.Model.Enums;
using System;
using System.Collections.Generic;

namespace Common.Entities
{


    public class StrategySummary
    {
        public IList<Strategy> Strategies { get; set; } = new List<Strategy>();
        public PositionSetEntity PositionSet { get; set; } = new PositionSetEntity();
        public int StopLossPoint { get; set; } = 800;
        public int ProfitPoint { get; set; } = 1500;

        public AddPositionAgainstTrendModel AddPositionAgainstTrend { get; set; } = new AddPositionAgainstTrendModel();
    }


    public class Strategy
    {

        public Strategy()
        {
            Init();
        }
        public bool IsActive { get; set; }

        /// <summary>
        /// 关闭反向订单
        /// </summary>
        public bool CloseReverseOrder { get; set; } = true;

        public OrderTypeEnum OrderType { get; set; } = OrderTypeEnum.Buy;
        public long Id { get; set; }
        public string StrategyName { get; set; }

        public PositionSetEntity PositionSet { get; set; } = new PositionSetEntity();
        public void Init()
        {
            IsActive = true;
            RsiBreakEntity = new RsiBreakEntity[2] { new RsiBreakEntity(), new Entities.RsiBreakEntity() };
            IsCloseBuy = true;
            IsCloseBuy = true;
            IsCloseSell = true;
            MaArrangeEntity = new List<MaArrangeEntity>() { new Entities.MaArrangeEntity(), new Entities.MaArrangeEntity() };
            MaCrossEntity = new List<MaCrossEntity>() { new Entities.MaCrossEntity(), new Entities.MaCrossEntity() };
            MacdZeroEntities = new List<MacdZeroEntity>() { new MacdZeroEntity(), new MacdZeroEntity() };
            MacdCrossEntities = new List<MacdCrossEnttiy>() { new MacdCrossEnttiy(), new MacdCrossEnttiy() };
        }


        ///// <summary>
        ///// 是否开多单
        ///// </summary>
        //public bool IsOpenBuy { get; set; } = true;



        ///// <summary>
        ///// 是否开空单
        ///// </summary>
        //public bool IsOpenSell { get; set; } = true;



        /// <summary>
        /// 是否关闭多单
        /// </summary>
        public bool IsCloseBuy { get; set; } = true;


        /// <summary>
        /// 是否关闭空单
        /// </summary>
        public bool IsCloseSell { get; set; } = true;



        public AddPositionAgainstTrendModel PositionAgainstTrend { get; set; } = new AddPositionAgainstTrendModel();


        ///// <summary>
        ///// 超买超卖
        ///// </summary>
        //public RsiOverBuyOverSellEntity RsiOverEntity { get; set; }



        /// <summary>
        /// Rsi突破开仓
        /// </summary>
        public RsiBreakEntity[] RsiBreakEntity { get; set; } = new RsiBreakEntity[2]{

            new RsiBreakEntity() {

                IsActive=false
            },new RsiBreakEntity() {
                IsActive=false
            }
            };


        public IList<MaArrangeEntity> MaArrangeEntity { get; set; }



        public IList<MaCrossEntity> MaCrossEntity { get; set; }

        public IList<MacdCrossEnttiy> MacdCrossEntities { get; set; }
        public IList<MacdZeroEntity> MacdZeroEntities { get; set; }






        public TradeFrequencyEnum TradeFrequency { get; set; } = TradeFrequencyEnum.Once;





        public DateTime CreateTime { get; set; } = DateTime.Now;


        /// <summary>
        /// 创建时间
        /// </summary>
        public string CreateTimeDes => CreateTime.ToString("yyyy-MM-dd HH:mm:ss");

        public LineEntity LineEntity { get; set; } = new LineEntity();
    }


    public enum OrderTypeEnum
    {

        Buy = 1,

        Sell = 2
    }

}
