using System;
using System.Windows.Forms;

namespace SuperEa
{
    public class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            //Application.Run(new RsiForm());
            // Application.Run(new DrawLineDialog());
            InteractionHelper.RunOpenDialog("tcp://43.156.78.26:" , 5556);
        }
    }
}
