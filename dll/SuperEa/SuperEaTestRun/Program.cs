using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

using Common;

using SuperEa;

namespace SuperEaTestRun {
    internal static class Program {
        /// <summary>
        /// 应用程序的主入口点。
        /// </summary>
        [STAThread]
        static void Main() {
            string path = "D:\\Program Files\\MetaTrader 5\\MQL5\\Experts\\mql5\\SuperEa\\SuperEa.dll";
            GuiController.ShowForm(path, "AutoDialog");
        }
    }
}
