using cAlgo.API.Internals;

namespace PercentHedgeApp
{
    public partial class MainForm : Form
    {
        string _mainSymbol;
        string _slaveSymbol;
        public MainForm(string mainSymbol, string slaveSymbol)
        {
            _mainSymbol = mainSymbol;
            _slaveSymbol = slaveSymbol;
            InitializeComponent();
        }
        public MainForm()
        {

            InitializeComponent();
        }
        private void MainForm_Load(object sender, EventArgs e)
        {

        }

        public void SetPrice(Symbol mainSymbol, Symbol slaveSymbol)
        {
            lblMain.Text = mainSymbol.Name;
            lblSlave.Text = slaveSymbol.Name;
            lblMainAsk.Text = mainSymbol.Ask.ToString();
            lblMainBid.Text = mainSymbol.Bid.ToString();
            lblSlaveAsk.Text = slaveSymbol.Ask.ToString();
            lblSlaveBid.Text = slaveSymbol.Bid.ToString();
        }

        private void button1_Click(object sender, EventArgs e)
        {

        }
    }
}
