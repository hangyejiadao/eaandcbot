using DoubleOilHedge.Model;
using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DoubleOilHedge
{
    public partial class HedgeDialog : Form
    {

        public HedgeDialog()
        {
            InitializeComponent();
        }
        public HedgeDialog(int mPort)
        {

            InitializeComponent();
            lblPort.Text = mPort.ToString();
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
            mainSymbol.Invoke((MethodInvoker)delegate { mainSymbol.Text = mainSymboltxt.ToString(); });
            lblMainAskPrice.Invoke((MethodInvoker)delegate { lblMainAskPrice.Text = mainAsktxt.ToString(); });
            lblMainBidPrice.Invoke((MethodInvoker)delegate { lblMainBidPrice.Text = mainBidtxt.ToString(); });


            slaveSymbol.Invoke((MethodInvoker)delegate { slaveSymbol.Text = slaveSymboltxt.ToString(); });
            lblSlaveAskPrice.Invoke((MethodInvoker)delegate { lblSlaveAskPrice.Text = slaveAskPricetxt.ToString(); });
            lblSlaveBidPrice.Invoke((MethodInvoker)delegate { lblSlaveBidPrice.Text = slaveBidPricetxt.ToString(); });
            //txtBalance.Invoke((MethodInvoker)delegate { txtBalance.Text = banlance.ToString(); });
            //txtProfit.Invoke((MethodInvoker)delegate { txtProfit.Text = profit.ToString(); });


            lblAskDiff.Invoke((MethodInvoker)delegate { lblAskDiff.Text = (double.Parse(mainAsktxt) - double.Parse(slaveAskPricetxt)).ToString(); });
            lblBidDiff.Invoke((MethodInvoker)delegate { lblBidDiff.Text = (double.Parse(mainBidtxt) - double.Parse(slaveBidPricetxt)).ToString(); });

        }


        public void SetPort(int Port)
        {
            lblPort.Invoke((MethodInvoker)delegate { lblPort.Text = Port.ToString(); });
        }

        private void buttonExt4_Click(object sender, EventArgs e)
        {

        }

        private void buttonExt8_Click(object sender, EventArgs e)
        {

        }

        private void buttonExt5_Click(object sender, EventArgs e)
        {

        }

        private void buttonExt7_Click(object sender, EventArgs e)
        {

        }

        private void buttonExt6_Click(object sender, EventArgs e)
        {

        }

        private async void buttonExt1_Click_1(object sender, EventArgs e)
        {

            await DoubleOilHedgeHelper.Request(DoubleOilHedgeHelper.GetZmqServerAddress(), HedgeStringConsts.MainSymbolBuy() + "?" + txtMainSymbolLot.Text + "|" + txtSlaveSymbolLot.Text, a =>
            {

            });
        }

        private void textBoxEx1_KeyUp(object sender, KeyEventArgs e)
        {

        }

        private async void buttonExt3_Click_1Async(object sender, EventArgs e)
        {
            await DoubleOilHedgeHelper.Request(DoubleOilHedgeHelper.GetZmqServerAddress(), HedgeStringConsts.SlaveSymbolSell() + "?" + txtMainSymbolLot.Text + "|" + txtSlaveSymbolLot.Text, a =>
            {

            });
        }
    }
}
