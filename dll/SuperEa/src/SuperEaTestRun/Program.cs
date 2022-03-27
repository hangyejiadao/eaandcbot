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
            Application.SetCompatibleTextRenderingDefault(false);
            //Application.Run(new RsiForm());
            // Application.Run(new DrawLineDialog());
            InteractionHelper.RunAutoDialog(@"D:\Program Files\MetaTrader 5\MQL5\Experts\mql5\SuperEa\lib", 5556);
            // Application.Run(new AutoDialog());
            //SortedList list = new SortedList();
            //list.Add(1, 1);
            //list.Add(2, 2);
            //list.Add(4, 4);
            //list.Add(9, 9);
            //list.Add(3, "123");

            //foreach (DictionaryEntry item in list)
            //{

            //    Console.WriteLine(item.Key);
            //    Console.WriteLine(item.Value);
            //}

            //SortedList data = new SortedList();



            //SortedSet<int> set=new  SortedSet<int>();
            //set.Add(1);
            //set.Add(2);
            //set.Add(0);
            //set.Add(9);
            //set.Add(4);
            //Console.WriteLine(set);
        }
    }
}
