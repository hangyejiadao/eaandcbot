using Common;
using Newtonsoft.Json;
using System;
using System.Threading;
using System.Windows.Forms;

namespace DoubleOilHedge
{
    public static class DoubleOilHedgeHelper
    {


        public static HedgeDialog mAutoDialog = new HedgeDialog();
        private static string mSymbol;
        private static int Port;

        public static string RunAutoDialog(int mPort)
        {
            var tmpath = AppDomain.CurrentDomain.BaseDirectory;
            try
            {

                Thread thread = new Thread(() =>
                {
                    //设置应用程序处理异常方式：ThreadException处理

                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                    //处理UI线程异常
                    Application.ThreadException += new System.Threading.ThreadExceptionEventHandler(Application_ThreadException);
                    //处理非UI线程异常
                    AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(CurrentDomain_UnhandledException);
                    #region 应用程序的主入口点 

                    //设置默认数据  
                    SetInitJson();
                    Port = SocketHelper.IsPortOccupedFun2(mPort);

                    //MessageBox.Show(Port.ToString());
                    CreateServer();

                    Application.Run(mAutoDialog);

                    #endregion
                });

                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                return String.Empty;
            }
            catch (Exception ex)
            {
                var error = JsonConvert.SerializeObject(ex);


                //  MessageBox.Show(str, "系统错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return error;
            }
        }


        public  static void SetTxt(string mainSymbol,string mAskPrice, string mBidPrice,
            string slaveSymbol, string sAskPrice, string sBidPrice)
        {
            mAutoDialog.SetSymbolInfo(mainSymbol, mAskPrice, mBidPrice, slaveSymbol, sAskPrice, sBidPrice);
        }

        private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
    
        }

        private static void Application_ThreadException(object sender, ThreadExceptionEventArgs e)
        {
            
        }

        private static void CreateServer()
        {

        }

        private static void SetInitJson()
        {

        }
    }
}
