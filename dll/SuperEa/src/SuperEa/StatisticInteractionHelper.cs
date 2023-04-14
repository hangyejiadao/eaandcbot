using Newtonsoft.Json;
using System.Threading;
using System.Windows.Forms;
using System;

namespace SuperEa
{
    public static class StatisticInteractionHelper
    {
        private static Statistic _mStatistic;

        static StatisticInteractionHelper()
        {
            _mStatistic = new Statistic();
        }
        public static string RunDialog()
        {
            var tmpath = AppDomain.CurrentDomain.BaseDirectory;
            try
            {
                Thread thread = new Thread(() =>
                {


                    #region 应用程序的主入口点  
                    Application.Run(_mStatistic);
                    #endregion
                });

                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                return String.Empty;
            }
            catch (Exception ex)
            {
                var error = JsonConvert.SerializeObject(ex);
                MessageBox.Show(ex.ToString(), "系统错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return error;
            }
        }


        public static void SetIndicatorData(string json)
        {
            _mStatistic.SetIndicatorData(json);
        }
    }
}
