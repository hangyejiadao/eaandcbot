using System;
using System.Linq;
using System.Windows.Forms;

using Common.Entities;
using Common.Helper;

using MtApi5;

namespace SuperEa {
    public partial class RsiForm : Form {
        private Data mData;
        public RsiForm(Data data) {
            InitializeComponent();
            mData = data;
        }
        public RsiForm() {
            InitializeComponent();
            mData = new Data();
        }

        private void RsiForm_Load(object sender, EventArgs e) {

            var risPeriod = EnumHelper.ConverEnumToKeyPair(typeof(ENUM_TIMEFRAMES)).ToList();
            var dicts = EnumHelper.ConverEnumToKeyPair(typeof(ENUM_APPLIED_PRICE)).ToList();


            #region rsi超买超卖
            cbRsiApplyPrice.Source = dicts;
            cbRsiApplyPrice.SelectedIndex = 0;
            cbRsiApplyPrice.BoxStyle = ComboBoxStyle.DropDownList;


            cbRsiBreakPeriod.Source = risPeriod;
            cbRsiBreakPeriod.SelectedIndex = 0;
            cbRsiBreakPeriod.BoxStyle = ComboBoxStyle.DropDownList;

            #endregion



            #region rsi突破进场

            RsiOverApplyPrice.Source = dicts;
            RsiOverApplyPrice.SelectedIndex = 0;
            RsiOverApplyPrice.BoxStyle = ComboBoxStyle.DropDownList;


            risOverPeriod.Source = risPeriod;
            risOverPeriod.SelectedIndex = 0;
            risOverPeriod.BoxStyle = ComboBoxStyle.DropDownList;

            #endregion




        }

        private void groupPanelExt2_Click(object sender, EventArgs e) {

        }

        private void btnSave_BtnClick(object sender, EventArgs e) {
            if (rsiOverSwitch.Checked) {
                var overPeriod = txtRsiOverPeriod.InputText;
                if (string.IsNullOrEmpty(overPeriod)) {
                    MessageBox.Show("请填写平均周期");
                } else {
                    mData.RsiOverEntity.Period = int.Parse(overPeriod); 
                }
                var rsiOverBuyValue = txtRsiOverBuy.InputText;
                if (!string.IsNullOrEmpty(rsiOverBuyValue)) {
                    MessageBox.Show("请填写超买值");
                } else mData.RsiOverEntity.OverBuyValue = int.Parse(rsiOverBuyValue);
                var rsiOverSellValue = txtRsiOverSell.InputText;
                if (!string.IsNullOrEmpty(rsiOverSellValue)) {
                    MessageBox.Show("请填写超卖值");
                } else mData.RsiOverEntity.OverSellValue = int.Parse(rsiOverSellValue);
            }
        }

        private void ucBtnExt2_BtnClick(object sender, EventArgs e) {
            this.Close();
        }

        private void ucSwitch1_CheckedChanged(object sender, EventArgs e) {
            mData.RsiBreakEntity.IsRsiBreak = ucSwitch1.Checked;
        }

        private void ucSwitch2_CheckedChanged(object sender, EventArgs e) {
            mData.RsiOverEntity.IsOverBuyOverSell = rsiOverSwitch.Checked;
        }
    }
}
