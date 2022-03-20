using System;
using System.Linq;
using System.Windows.Forms;

using Common.Entities;
using Common.Helper;

using MtApi5;

namespace SuperEa {
    public partial class RsiForm : Form {
        private Data mData;
        private Action<Data> mCallBack;
        public RsiForm(Data data, Action<Data> CallBack) {
            InitializeComponent();
            mData = data;
            mCallBack = CallBack;
        }
        public RsiForm() {
            InitializeComponent();
            mData = new Data();
        }

        private void RsiForm_Load(object sender, EventArgs e) {

            var risPeriod = EnumHelper.ConverEnumToKeyPair(typeof(ENUM_TIMEFRAMES)).ToList();
            var dicts = EnumHelper.ConverEnumToKeyPair(typeof(ENUM_APPLIED_PRICE)).ToList();


            #region rsi超买超卖
            rsiOverSwitch.Checked = mData.RsiOverEntity.IsOverBuyOverSell;
            txtRsiOverPeriod.InputText = mData.RsiOverEntity.Period.ToString();
            txtRsiOverBuy.InputText = mData.RsiOverEntity.OverBuyValue.ToString();
            txtRsiOverSell.InputText = mData.RsiOverEntity.OverSellValue.ToString();
            RsiOverApplyPrice.Source = dicts;
            RsiOverApplyPrice.SelectedValue = ((int)mData.RsiOverEntity.Applied_Price).ToString();
            RsiOverApplyPrice.BoxStyle = ComboBoxStyle.DropDownList;


            risOverPeriod.Source = risPeriod;
            risOverPeriod.SelectedValue = ((int)mData.RsiOverEntity.Time).ToString();
            risOverPeriod.BoxStyle = ComboBoxStyle.DropDownList; 
            #endregion



            #region rsi突破进场

            cbRsiApplyPrice.Source = dicts;
            cbRsiApplyPrice.SelectedValue = ((int)mData.RsiBreakEntity.Applied_Price).ToString();
            cbRsiApplyPrice.BoxStyle = ComboBoxStyle.DropDownList;


            cbRsiBreakPeriod.Source = risPeriod;
            cbRsiBreakPeriod.SelectedValue = ((int)mData.RsiBreakEntity.Time).ToString(); ;
            cbRsiBreakPeriod.BoxStyle = ComboBoxStyle.DropDownList;


            rsiIsBreak.Checked = mData.RsiBreakEntity.IsRsiBreak;
            txtRsiBreakPeriod.InputText = mData.RsiBreakEntity.Period.ToString();
            txtRsiBreakBuy.InputText = mData.RsiBreakEntity.BreakBuyValue.ToString();
            txtRsiBreakSell.InputText = mData.RsiBreakEntity.BreakSellValue.ToString();
             
            #endregion
            

             
             
        }

        private void groupPanelExt2_Click(object sender, EventArgs e) {

        }

        private void btnSave_BtnClick(object sender, EventArgs e) {
            SaveOver();
            SaveBreak();
            if (mCallBack != null) {
                mCallBack.Invoke(mData);
            }
            this.Close();
        }

        private void SaveOver()
        {
            mData.RsiOverEntity.IsOverBuyOverSell = rsiOverSwitch.Checked;
            if (rsiOverSwitch.Checked)
            {
                var overPeriod = txtRsiOverPeriod.InputText;
                if (string.IsNullOrEmpty(overPeriod))
                {
                    MessageBox.Show("请填写平均周期");
                }
                else
                {
                    mData.RsiOverEntity.Period = int.Parse(overPeriod);
                }
                var rsiOverBuyValue = txtRsiOverBuy.InputText;
                if (string.IsNullOrWhiteSpace(rsiOverBuyValue))
                {
                    MessageBox.Show("请填写超买值");
                }
                else mData.RsiOverEntity.OverBuyValue = int.Parse(rsiOverBuyValue);
                var rsiOverSellValue = txtRsiOverSell.InputText;
                if (string.IsNullOrWhiteSpace(rsiOverSellValue))
                {
                    MessageBox.Show("请填写超卖值");
                }
                else mData.RsiOverEntity.OverSellValue = int.Parse(rsiOverSellValue);
                Enum.TryParse(risOverPeriod.SelectedValue, out ENUM_TIMEFRAMES t);
                mData.RsiOverEntity.Time = t;
                Enum.TryParse(RsiOverApplyPrice.SelectedValue, out ENUM_APPLIED_PRICE rsiOverApply);
                mData.RsiOverEntity.Applied_Price = rsiOverApply;
            }
        }

        private void SaveBreak()
        {
            mData.RsiBreakEntity.IsRsiBreak = rsiIsBreak.Checked;
            if (rsiIsBreak.Checked)
            {
                var isBreakPeriod = txtRsiBreakPeriod.InputText;
                if (string.IsNullOrEmpty(isBreakPeriod))
                {
                    MessageBox.Show("请填写平均周期");
                }
                else
                {
                    mData.RsiBreakEntity.Period = int.Parse(isBreakPeriod);
                }
                var rsiBreakBuy = txtRsiBreakBuy.InputText;
                if (string.IsNullOrWhiteSpace(rsiBreakBuy))
                {
                    MessageBox.Show("请填写超买值");
                }
                else mData.RsiBreakEntity.BreakBuyValue = int.Parse(rsiBreakBuy);


                var rsiBreakSell = txtRsiBreakSell.InputText;
                if (string.IsNullOrWhiteSpace(rsiBreakSell))
                {
                    MessageBox.Show("请填写超卖值");
                }
                else mData.RsiBreakEntity.BreakSellValue = int.Parse(rsiBreakSell);


                Enum.TryParse(cbRsiBreakPeriod.SelectedValue, out ENUM_TIMEFRAMES rsiBreakTime);
                mData.RsiBreakEntity.Time = rsiBreakTime;
                Enum.TryParse(cbRsiApplyPrice.SelectedValue, out ENUM_APPLIED_PRICE rsiBreakApply);
                mData.RsiBreakEntity.Applied_Price = rsiBreakApply;

            }
        }

        private void ucBtnExt2_BtnClick(object sender, EventArgs e) {
            this.Close();
        }



         



    }
}
