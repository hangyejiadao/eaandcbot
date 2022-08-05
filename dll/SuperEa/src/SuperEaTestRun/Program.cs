using System;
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

            TestForm d = new TestForm();
            // d.ShowDialog();
            //  Application.Run(d);
            //  Application.Run(new DrawLineDialog(5556));

            InteractionHelper.RunAutoDialog(6666);
            InteractionHelper.AddPosition(0, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), 23, 12, 0.01, 1.2323, 0, 0, 2.232, "XAUUSD", 0, "");

            InteractionHelper.AddPositonExecute(20, 20000);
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
