using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

using Common;
using Common.Entities;
using Common.Helper;

using Newtonsoft.Json;

namespace SuperEa
{
    public static class InteractionHelper
    {
        private static AutoDialog mAutoDialog = new AutoDialog();
        private static LogHelper Log;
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

        public static void Remove()
        {
            mAutoDialog.Dispose();
        }


        public static int GetCount()
        {
            return GuiEventSys.GetCount();
        }




        /// <summary>
        /// Get event
        /// </summary>
        /// <param name="event_n">Number of event</param>
        /// <param name="el_name">element name</param>
        /// <param name="id">Event type</param>
        /// <param name="lparam">long value</param>
        /// <param name="dparam">double value</param>
        /// <param name="sparam">string value</param>
        public static void GetEvent(ref string el_name, ref int id, ref long lparam, ref double dparam, ref string sparam)
        {
            var e = GuiEventSys.events.Dequeue();
            el_name = e.el_name;
            id = (int)e.id;
            lparam = e.lparam;
            dparam = e.dparam;
            sparam = e.sparam;
        }




        public static void SetLogHelper(string path)
        {
            FileInfo file = new FileInfo(path);
            var configpath = file.DirectoryName + "\\lib\\";
            try
            {
                Log = new LogHelper(configpath, typeof(InteractionHelper));
                Log.Warn("日志系统配置成功");
            }
            catch (Exception ex)
            {
                throw new Exception("日志配置文件缺失");

            } 
        }


    }

}
