using DoubleOilHedge.Helper;
using DoubleOilHedge.Models;

using HZH_Controls;

namespace DoubleOilHedge.Cusotmer {
    public partial class OpenCondition : Form {
        private HedgeStrategy _HedgeStrategy;
        private Action<HedgeStrategy> _CallBack;
        public OpenCondition(HedgeStrategy hedgeStrategy, Action<HedgeStrategy> callBack) {
            _HedgeStrategy = hedgeStrategy;
            _CallBack = callBack;
            InitializeComponent();
            ShowData();
        }


        private void ShowData() {
            txtOverMasterVolme.Text = _HedgeStrategy.OpenConditionStrategy.MaxStrategy.PositionSet.MainPositionSize.ToString();
            txtOverSlaveVolme.Text = _HedgeStrategy.OpenConditionStrategy.MaxStrategy.PositionSet.MainPositionSize.ToString();
            switchOpenMax.Checked = _HedgeStrategy.OpenConditionStrategy.MaxStrategy.IsActive;
            txtMaxOpenValue.Text = _HedgeStrategy.OpenConditionStrategy.MaxStrategy.MaxValue.ToString();
            switchGreaterMainTradeType.Checked = _HedgeStrategy.OpenConditionStrategy.MaxStrategy.MainSymbolTrade == cAlgo.API.TradeType.Buy;
            swithGreaterSlaveTradeType.Checked = _HedgeStrategy.OpenConditionStrategy.MaxStrategy.SlaveSymbolTrade == cAlgo.API.TradeType.Buy;

            switchOpenMin.Checked = _HedgeStrategy.OpenConditionStrategy.MinStrategy.IsActive;
            txtMinValue.Text = _HedgeStrategy.OpenConditionStrategy.MinStrategy.MinValue.ToString();
            swtichMinMainTradeType.Checked = _HedgeStrategy.OpenConditionStrategy.MinStrategy.MainSymbolTrade == cAlgo.API.TradeType.Buy;
            swtichMinSlaveTradeType.Checked = _HedgeStrategy.OpenConditionStrategy.MinStrategy.SlaveSymbolTrade == cAlgo.API.TradeType.Buy;
            txtLessMasterVolme.Text = _HedgeStrategy.OpenConditionStrategy.MinStrategy.PositionSet.MainPositionSize.ToString();
            txtLessSlaveVolme.Text = _HedgeStrategy.OpenConditionStrategy.MinStrategy.PositionSet.SlavePositionSize.ToString();

        }

        private void OpenCondition_Load_1(object sender, EventArgs e) {
            this.StartPosition = FormStartPosition.CenterScreen;
        }






        private void txtMaxOpenValue_TextChanged(object sender, EventArgs e) {
            _HedgeStrategy.OpenConditionStrategy.MaxStrategy.MaxValue = (txtMaxOpenValue.Text.GetDouble());

        }

        private void txtMinValue_Click(object sender, EventArgs e) {
            _HedgeStrategy.OpenConditionStrategy.MinStrategy.MinValue = (txtMinValue.Text.GetDouble());

        }

        private void swtichMinSlaveTradeType_Click(object sender, EventArgs e) {
            _HedgeStrategy.OpenConditionStrategy.MinStrategy.SlaveSymbolTrade = swtichMinSlaveTradeType.Checked ? cAlgo.API.TradeType.Buy : cAlgo.API.TradeType.Sell;


        }


        private void switchOpenMax_CheckedChanged(object sender, UI.hml.控件.SwitchButtonExt.CheckedChangedEventArgs e) {
            _HedgeStrategy.OpenConditionStrategy.MaxStrategy.IsActive = this.switchOpenMax.Checked;

        }

        private void switchOpenMin_CheckedChanged(object sender, UI.hml.控件.SwitchButtonExt.CheckedChangedEventArgs e) {
            _HedgeStrategy.OpenConditionStrategy.MinStrategy.IsActive = this.switchOpenMin.Checked;

        }

        private void switchGreaterMainTradeType_CheckedChanged(object sender, UI.hml.控件.SwitchButtonExt.CheckedChangedEventArgs e) {
            //true为多 false为空
            _HedgeStrategy.OpenConditionStrategy.MaxStrategy.MainSymbolTrade = switchGreaterMainTradeType.Checked ? cAlgo.API.TradeType.Buy : cAlgo.API.TradeType.Sell;

        }

        private void swithGreaterSlaveTradeType_CheckedChanged(object sender, UI.hml.控件.SwitchButtonExt.CheckedChangedEventArgs e) {
            _HedgeStrategy.OpenConditionStrategy.MaxStrategy.SlaveSymbolTrade = swithGreaterSlaveTradeType.Checked ? cAlgo.API.TradeType.Buy : cAlgo.API.TradeType.Sell;

        }

        private void swtichMinMainTradeType_CheckedChanged(object sender, UI.hml.控件.SwitchButtonExt.CheckedChangedEventArgs e) {
            _HedgeStrategy.OpenConditionStrategy.MinStrategy.MainSymbolTrade = swtichMinMainTradeType.Checked ? cAlgo.API.TradeType.Buy : cAlgo.API.TradeType.Sell;

        }

        private void swtichMinSlaveTradeType_CheckedChanged(object sender, UI.hml.控件.SwitchButtonExt.CheckedChangedEventArgs e) {
            _HedgeStrategy.OpenConditionStrategy.MinStrategy.SlaveSymbolTrade = swtichMinSlaveTradeType.Checked ? cAlgo.API.TradeType.Buy : cAlgo.API.TradeType.Sell;

        }

        private void txtMinValue_TextChanged(object sender, EventArgs e) {


            _HedgeStrategy.OpenConditionStrategy.MinStrategy.MinValue = (txtMinValue.Text.GetDouble());

        }

        private void txtMaxOpenValue_KeyPress(object sender, KeyPressEventArgs e) {
            if (((int)e.KeyChar < 48 || (int)e.KeyChar > 57) && (int)e.KeyChar != 8 && (int)e.KeyChar != 46)
                e.Handled = true;
            //小数点的处理。
            if ((int)e.KeyChar == 46) //小数点                          
            {
                if (txtMaxOpenValue.Text.Length <= 0)
                    e.Handled = true;   //小数点不能在第一位
                else {
                    float f;
                    float oldf;
                    bool b1 = false, b2 = false;
                    b1 = float.TryParse(txtMaxOpenValue.Text, out oldf);
                    b2 = float.TryParse(txtMaxOpenValue.Text + e.KeyChar.ToString(), out f);
                    if (b2 == false) {
                        if (b1 == true)
                            e.Handled = true;
                        else
                            e.Handled = false;
                    }
                }
            }
        }

        private void txtMinValue_KeyPress(object sender, KeyPressEventArgs e) {
            if (((int)e.KeyChar < 48 || (int)e.KeyChar > 57) && (int)e.KeyChar != 8 && (int)e.KeyChar != 46)
                e.Handled = true;
            //小数点的处理。
            if ((int)e.KeyChar == 46) //小数点                          
            {
                if (txtMinValue.Text.Length <= 0)
                    e.Handled = true;   //小数点不能在第一位
                else {
                    float f;
                    float oldf;
                    bool b1 = false, b2 = false;
                    b1 = float.TryParse(txtMinValue.Text, out oldf);
                    b2 = float.TryParse(txtMinValue.Text + e.KeyChar.ToString(), out f);
                    if (b2 == false) {
                        if (b1 == true)
                            e.Handled = true;
                        else
                            e.Handled = false;
                    }
                }
            }
        }

        private void buttonExt1_Click(object sender, EventArgs e) {
            _CallBack?.Invoke(_HedgeStrategy);
            this.Close();
        }

        private void buttonExt2_Click(object sender, EventArgs e) {
            this.Close();
        }

        private void textBoxEx1_TextChanged(object sender, EventArgs e) {
            _HedgeStrategy.OpenConditionStrategy.MaxStrategy.PositionSet.MainPositionSize = txtOverMasterVolme.Text.GetFloat();
        }

        private void textBoxEx2_TextChanged(object sender, EventArgs e) {
            _HedgeStrategy.OpenConditionStrategy.MaxStrategy.PositionSet.MainPositionSize = txtOverSlaveVolme.Text.GetFloat();

        }

        private void txtLessMasterVolme_TextChanged(object sender, EventArgs e) {
            _HedgeStrategy.OpenConditionStrategy.MinStrategy.PositionSet.MainPositionSize = txtLessMasterVolme.Text.GetFloat();
        }

        private void txtLessSlaveVolme_TextChanged(object sender, EventArgs e) {
            _HedgeStrategy.OpenConditionStrategy.MinStrategy.PositionSet.SlavePositionSize = txtLessSlaveVolme.Text.GetFloat();
        }

        private void button1_Click(object sender, EventArgs e) {
           
        }
    }
}
