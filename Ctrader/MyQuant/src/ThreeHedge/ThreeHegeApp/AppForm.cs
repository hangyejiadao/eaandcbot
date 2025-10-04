using Algrithms;

using cAlgo.API;

namespace ThreeHegeApp {
    public partial class AppForm : Form {
        private readonly Robot _robot;

        public AppForm(Robot robot) {
            _robot = robot;
            InitializeComponent();

        }



        private void AppForm_Load(object sender, EventArgs e) {

        }

        public void UpdateSymbolInfos(SymbolDataInfo mainSymbol, SymbolDataInfo firstsymbol, SymbolDataInfo secondSymbol) {
            BeginInvoke(() => {
                lblMainName.Text = mainSymbol.Name;
                lblFirstName.Text = firstsymbol.Name;
                lblSecondName.Text = secondSymbol.Name;
                lblAsk.Text = mainSymbol.Ask.ToString();
                lblBId.Text = mainSymbol.Bid.ToString();
                lblFirstSlaveAsk.Text = firstsymbol.Ask.ToString();
                lblFirstSlaveBid.Text = firstsymbol.Bid.ToString();
                lblSecondAsk.Text = secondSymbol.Ask.ToString();
                lblSecondBid.Text = secondSymbol.Bid.ToString();
                //¼ÆËã»ý
                lblAskJi.Text = (firstsymbol.Ask * secondSymbol.Ask).ToString();
                lblBidJi.Text = (firstsymbol.Bid * secondSymbol.Bid).ToString();
            });

        }
    }
}