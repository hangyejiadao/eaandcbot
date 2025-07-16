namespace HedgeUI
{
    public partial class MainForm : Form
    {
        public MainForm()
        {
            InitializeComponent();
        }
        private string MainSymbol;
        private string SlaveSymbol;

        public MainForm(string mMainSymbol, string mSlaveSymbol)
        {
            lblMainSymbol.Text = mMainSymbol;
            lblSlaveSymbol.Text = mSlaveSymbol;
            MainSymbol = mMainSymbol;
            SlaveSymbol = mSlaveSymbol;
        }



        private void MainForm_Load(object sender, EventArgs e)
        {

        }

        private void button1_Click(object sender, EventArgs e)
        {

        }
    }
}
