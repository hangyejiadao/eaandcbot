namespace Common
{
    public static class StringConsts
    {

        public const string BasePath = "tcp://localhost:";

        public const string SuperEa = "\\MQL5\\Libraries\\SuperEa\\";


        public const string Libraries = "\\MQL5\\Libraries\\";


        public const string Config = "\\{0}Config.json";

        public static string ACCOUNTBALANCE()
        {
            return "/api/ACCOUNTBALANCE";
        }

        public static string GetAccount()
        {
            return "/api/GetAccount";
        }


        /// <summary>
        /// 关闭所有订单
        /// </summary>
        //[Description("关闭所有订单")]
        public static string CloseAllOrder()
        {
            return "/api/CloseAllOrder";
        }

        /// <summary>
        /// 关闭所有多单
        /// </summary>
        //[Description("关闭所有多单")
        public static string CloseAllBuyOrder()
        {
            return "/api/CloseAllBuyOrder";
        }

        /// <summary>
        /// 关闭所有空单
        /// </summary>
        //[Description("关闭所有空单")]


        public static string CloseAllSellOrder()
        {
            return "/api/CloseAllSellOrder";
        }



        public static string LocalHost()
        {
            return "tcp://localhost:";
        }



        public static string Buy()
        {
            return "/api/Buy";
        }


        public static string Sell()
        {
            return "/api/Sell";
        }


        public static string GetIndicatorData()
        {
            return "/api/GetIndicatorData";
        }



        public static string SetAllTp()
        {
            return "/api/SetAllTp";
        }



        public static string GuaBuy()
        {
            return "/api/GuaBuy";
        }



        public static string GuaSell()
        {
            return "/api/GuaSell";
        }





        public static bool StartWith(string data, string txt)
        {
            return data.StartsWith(txt);
        }



        /// <summary>
        /// getData
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        public static string getData(string data)
        {
            var txt = data.Substring(data.IndexOf('?') + 1, data.Length - data.IndexOf('?') - 1);
            return txt;
        }


        public static void getGuaData(string txt, ref string guaStartPrice)
        {

        }

        public static string UpBreakBuy()
        {
            return "/api/UpBreak";
        }

        public static string DownBreakSell()
        {
            return "/api/DownBreakSell";
        }

        /// <summary>
        /// 上虚破空单
        /// </summary>
        /// <returns></returns>
        public static string UpVirtualBreakSell()
        {
            return "/api/UpVirtualBreakSell";
        }
        /// <summary>
        /// 下 虚破多单
        /// </summary>
        /// <returns></returns>
        public static string DownVirtualBreakBuy()
        {
            return "/api/DownVirtualBreakBuy";
        }
        /// <summary>
        /// 上实破趋势线多单
        /// </summary>
        /// <returns></returns>
        public static string UpRealBeakTrendLineBuy()
        {
            return "/api/UpRealBeakTrendLineBuy";
        }
        /// <summary>
        /// 下实破趋势线空单
        /// </summary>
        /// <returns></returns>
        public static string DownRealBreakTrendLineSell()
        {
            return "/api/DownRealBreakTrendLineSell";
        }
        /// <summary>
        /// 上虚破趋势线空单
        /// </summary>
        /// <returns></returns>
        public static string UpVirtualBreakTrendLineSell()
        {
            return "/api/UpVirtualBreakTrendLineSell";
        }
        /// <summary>
        /// 下虚破趋势线多单
        /// </summary>
        /// <returns></returns>
        public static string DownVirtualBreakTrendLineBuy()
        {
            return "/api/DownVirtualBreakTrendLineBuy";
        }


        /// <summary>
        /// 测试通知
        /// </summary>
        /// <returns></returns>
        public static string TestInfo()
        {
            return "/api/TestInfo";
        }
    }
}
