using cAlgo.API;
using cAlgo.API.Internals;

namespace PercentHedgeApp
{
    public partial class MainForm : Form
    {
        string _mainSymbol;
        string _slaveSymbol;
        private readonly DoubleSymbolPercentHedgeRobot robot;
        public MainForm(string mainSymbol, string slaveSymbol, DoubleSymbolPercentHedgeRobot mrobot)
        {
            _mainSymbol = mainSymbol;
            _slaveSymbol = slaveSymbol;
            robot = mrobot;
            InitializeComponent();
        }

        private void MainForm_Load(object sender, EventArgs e)
        {

        }

        public void SetPrice(Symbol mainSymbol, Symbol slaveSymbol, double maxDiff, double minDiff)
        {
            lblMain.Text = mainSymbol.Name;
            lblSlave.Text = slaveSymbol.Name;
            lblMainAsk.Text = mainSymbol.Ask.ToString();
            lblMainBid.Text = mainSymbol.Bid.ToString();
            lblSlaveAsk.Text = slaveSymbol.Ask.ToString();
            lblSlaveBid.Text = slaveSymbol.Bid.ToString();
            lblAskDiff.Text = mainSymbol.Ask - slaveSymbol.Ask + "";
            lblBidDiff.Text = mainSymbol.Bid - slaveSymbol.Bid + "";
            lblMaxDiff.Text = maxDiff + "";
            lblMinDiff.Text = minDiff + "";


        }



        public void SetPercent(double mPercent)
        {
            lblPercent.Text = mPercent.ToString();
        }




        private void button1_Click(object sender, EventArgs e)
        {

        }

        private void button2_Click(object sender, EventArgs e)
        {


            robot.CloseMainSymbol(TradeType.Buy);


        }

        private void button3_Click(object sender, EventArgs e)
        {


            robot.CloseMainSymbol(TradeType.Sell);

        }

        private void button4_Click(object sender, EventArgs e)
        {
            var _lotstr = txtLot.Text;
            if (double.TryParse(_lotstr, out var _lot))
            {
                robot.ExecuteOrder(TradeType.Buy, _lot * 1000);
            }

        }

        private void button5_Click(object sender, EventArgs e)
        {
            var _lotstr = txtLot.Text;
            if (double.TryParse(_lotstr, out var _lot))
            {
                robot.ExecuteOrder(TradeType.Sell, _lot*1000);
            }
        }

        private void button6_Click(object sender, EventArgs e)
        {

        }
    }
}
