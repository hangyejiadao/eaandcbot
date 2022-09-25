using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using Common;
using Common.Helper;

using Newtonsoft.Json;

namespace DoubleVarietiesHedging {
    public static class DoubleHedgingInter {

        public static Hedge mAutoDialog = new Hedge();
        private static string mSymbol;
        private static int Port;
        private static LogHelper Log;
        private static PositionHelper mPositionHelper = new PositionHelper();
        public static string RunAutoDialog(int mPort) {
            var tmpath = AppDomain.CurrentDomain.BaseDirectory;
            try {
                Thread thread = new Thread(() => {
                    //设置应用程序处理异常方式：ThreadException处理
                   // Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                    //处理UI线程异常
                   /// Application.ThreadException += new System.Threading.ThreadExceptionEventHandler(Application_ThreadException);
                    //处理非UI线程异常
                   // AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(CurrentDomain_UnhandledException);
                    #region 应用程序的主入口点 
                   // SetLogHelper();
                    //如果端口被占用  
                  //  SetInitJson();
                    Port = SocketHelper.IsPortOccupedFun2(mPort);
                    //MessageBox.Show(Port.ToString());
                   // CreateServer();
                    if (Log != null) {

                        mPositionHelper.SetLogHelper(Log);
                    }
                    Application.Run(mAutoDialog);
                    #endregion
                });

                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                return String.Empty;
            } catch (Exception ex) {
                var error = JsonConvert.SerializeObject(ex);
               // string str = GetExceptionMsg(ex, string.Empty);
             //   Log.Error(str);
             //   MessageBox.Show(str, "系统错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
              //  return error;
            }
            return "";
        }

    }
}
