using Common;
using Common.Helper;

using Newtonsoft.Json;

using SuperEa.Entities;

using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace SuperEa
{
    public static class InteractionHelper
    {
        private static AutoDialog mAutoDialog = new AutoDialog();
        public static string RunAutoDialog()
        {
            try
            {
                Thread thread = new Thread(() =>
                {
                    Application.Run(mAutoDialog);
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                return String.Empty;
            }
            catch (Exception ex)
            {
                var error = JsonConvert.SerializeObject(ex);
                return error;
            }
        }

        public static string TestA(string path)
        {
            try
            {
                var file = new FileInfo(path);
                var log = new LogHelper(path, typeof(GuiController));
                log.Warn("asdfasdf");
                return "";
            }
            catch (Exception ex)
            {
                return ex.StackTrace;
            }
        }


        /// <summary>
        /// 获取数据
        /// </summary>
        /// <returns></returns>
        public static Data GetData()
        {
            return mAutoDialog.mData;
        }


        public static string TestC(string path)
        {
            string json = JsonConvert.SerializeObject(mAutoDialog.mData);
            return json;
        } 
    }
}
