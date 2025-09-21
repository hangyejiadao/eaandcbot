namespace DoubleSymbolPercentHedge.Enums;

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
        lblMainSymbol.Text = mSlaveSymbol;
        MainSymbol = mMainSymbol;
        SlaveSymbol = mSlaveSymbol;
    }



 
}
