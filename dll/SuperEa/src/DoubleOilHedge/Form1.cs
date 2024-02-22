using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DoubleOilHedge
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
        }

        private void buttonExt1_Click(object sender, EventArgs e)
        {

        }

        private void buttonExt2_Click(object sender, EventArgs e)
        {

        }

        private void buttonExt3_Click(object sender, EventArgs e)
        {

        }

        private void Form1_Load(object sender, EventArgs e)
        {

        }


        public void SetSymbolInfo(string mainSymboltxt, string mainAsktxt, string mainBidtxt,
            string slaveSymboltxt, string slaveAskPricetxt, string slaveBidPricetxt)
        {
            mainSymbol.Invoke((MethodInvoker)delegate { mainSymbol.Text = mainSymbol.ToString(); });
            mainAsk.Invoke((MethodInvoker)delegate { mainAsk.Text = bid.ToString(); });
            txtBalance.Invoke((MethodInvoker)delegate { txtBalance.Text = banlance.ToString(); });
            txtProfit.Invoke((MethodInvoker)delegate { txtProfit.Text = profit.ToString(); });

        }

        private void buttonExt4_Click(object sender, EventArgs e)
        {

        }
    }
}
