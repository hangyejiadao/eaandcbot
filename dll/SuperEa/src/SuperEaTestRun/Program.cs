using SuperEa;

using System;
using System.Windows.Forms;

namespace SuperEaTestRun
{
    internal static class Program
    {
        /// <summary>
        /// 应用程序的主入口点。
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            // Application.SetCompatibleTextRenderingDefault(true);

            // TestForm d = new TestForm();
            // d.ShowDialog();
            //  Application.Run(d);
            //  Application.Run(new DrawLineDialog(5556));

            // InteractionHelper.RunAutoDialog(6666);

            //  InteractionHelper.Clear();
            //   InteractionHelper.AddPosition(0, "2022.08.05 07:36:45", 0, 23203024, 0.01, 23208.670000000001891749, -1588, 911, 0, "BTCUSDm", 0, "");
            //  InteractionHelper.AddPosition(0, "2022.08.05 07:36:45", 0, 23203024, 0.01, 23208.670000000001891749, -1588, 911, 0, "BTCUSDm", 1, "");
            //  InteractionHelper.AddOrder(23215376, 2, "from:23203024,point:800", 22408.66999999999825377, 24119.83000000000174623, 21619.83000000000174623, 0.01, "BTCUSDm");

            //InteractionHelper.AddPositonExecute(10, 112);
            InteractionHelper.RunOpenDialog("tcp://43.156.78.26:", 5557);


        }
    }
}
