namespace Common.Entities {
    public class Data {
        /// <summary>
        /// 是否开多单
        /// </summary>
        public bool IsOpenBuy { get; set; }



        /// <summary>
        /// 是否开空单
        /// </summary>
        public bool IsOpenSell { get; set; }



        /// <summary>
        /// 是否关闭多单
        /// </summary>
        public bool IsCloseBuy { get; set; }


        /// <summary>
        /// 是否关闭空单
        /// </summary>
        public bool IsCloseSell { get; set; }






        /// <summary>
        /// 超买超卖
        /// </summary>
        public RsiOverBuyOverSellEntity RsiOverBuyOverSellEntity { get; set; }



        /// <summary>
        /// Rsi突破开仓
        /// </summary>
        public RsiBreakEntity RsiBreakEntity { get; set; }





    }
}
