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

        private void MainForm_Load(object sender, EventArgs e)
        {

        }
    }
}
