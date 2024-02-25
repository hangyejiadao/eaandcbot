using Common;
using NetMQ;
using NetMQ.Sockets;
using Newtonsoft.Json;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DoubleOilHedge
{
    public static class DoubleOilHedgeHelper
    {


        public static HedgeDialog mAutoDialog;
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

                    mAutoDialog = new HedgeDialog(Port);
                    //设置默认数据  
                    SetInitJson();

                    // mAutoDialog.SetPort(Port);
                    //MessageBox.Show(Port.ToString());

                    Port = SocketHelper.IsPortOccupedFun2(mPort);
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


                MessageBox.Show(error, "系统错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return error;
            }
        }





        private static void SetInitJson()
        {

        }

        public static void SetTxt(string mainSymbol, string mAskPrice, string mBidPrice,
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


        static ResponseSocket server;

        public static bool CreateServer()
        {

            string url = @"tcp://localhost:" + Port;
            server = new ResponseSocket(url);

            return true;


        }

        public static bool ReceiveFrameString(out string res)
        {
            if (server == null)
            {
                res = "";
                return false;
            }
            bool t = server.TryReceiveFrameString(out res);
            return t;
        }


        public static void SendFrame(string txt)
        {
            server.SendFrame(txt);
        }


        public static void Dispose()
        {
            string url = @"tcp://localhost:" + Port;
            server.Disconnect(url);
            server.Close();
            server.Dispose();
        }


        /// <summary>
        ///Response
        /// </summary>
        /// <param name="path"></param>
        /// <param name="api"></param>
        /// <param name="action"></param>
        /// <returns></returns>
        public static async Task Request(string path, string api, Action<string> action)
        {
            await Task.Run(() =>
            {
                using (var client = new RequestSocket(path))
                {

                    client.SendFrame(api);
                    var res = client.ReceiveFrameString();
                    //Log.Error($"path:{path}" + $"  api:{api}" + $" res:{res}");
                    action(res);
                }
            });
        }

        public static string GetZmqServerAddress()
        {
            string address = "tcp://localhost:" + Port;
            return address;
        }

    }
}
