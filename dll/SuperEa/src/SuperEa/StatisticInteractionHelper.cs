using Newtonsoft.Json;
using System.Threading;
using System.Windows.Forms;
using System;

namespace SuperEa
{
    public static class StatisticInteractionHelper
    {
        private static Statistic _mStatistic = new Statistic();
        private static object _lock = new object();
        public static string Run(   )
        { 
            try
            {
 
                    Thread thread = new Thread(() =>
                    {

                        #region 应用程序的主入口点  
                        Application.Run(GetInstance());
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

        public static Statistic GetInstance() { 
            if (_mStatistic == null) {
                lock (_lock) {
                    if (_mStatistic == null) {
                        _mStatistic = new Statistic();
                    }
                }
            }
            return _mStatistic;
        }

        public static void SetIndicatorData(string json)
        {
            if (GetInstance().IsHandleCreated) {
                GetInstance().SetIndicatorData(json);
            } 
        }


        public static void CloseDialog(string json) {
            GetInstance()?.Close();
            GetInstance()?.Dispose();
        }
    }
}
