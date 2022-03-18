using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

using SuperEa;

namespace SuperEaTestRun {
    internal static class Program {
        /// <summary>
        /// 应用程序的主入口点。
        /// </summary>
        [STAThread]
        static void Main() {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
             //Application.Run(new RsiForm());
           // Application.Run(new DrawLineDialog());
           Application.Run(new AutoDialog());
        }
    }
}
