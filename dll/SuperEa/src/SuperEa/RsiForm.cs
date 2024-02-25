using Common.Entities;
using Common.Helper;
using MtApi5;
using System;
using System.Linq;
using System.Windows.Forms;

namespace SuperEa
{
    public partial class RsiForm : Form
    {
        private Strategy mData;
        private Action<Strategy> mCallBack;
        public RsiForm(Strategy data, Action<Strategy> CallBack)
        {
            InitializeComponent();
            mData = data;
            mCallBack = CallBack;
        }
        public RsiForm()
        {
            InitializeComponent();
            mData = new Strategy();
        }

        private void RsiForm_Load(object sender, EventArgs e)
        {

            var risPeriod = EnumHelper.ConverEnumToKeyPair(typeof(ENUM_TIMEFRAMES)).ToList();
            var dicts = EnumHelper.ConverEnumToKeyPair(typeof(ENUM_APPLIED_PRICE)).ToList();


            #region rsi超买超卖

            #endregion


            #region rsi突破进场1

            cbRsiApplyPrice.Source = dicts;
            cbRsiApplyPrice.SelectedValue = ((int)mData.RsiBreakEntity[0].Applied_Price).ToString();
            cbRsiApplyPrice.BoxStyle = ComboBoxStyle.DropDownList;

            cbRsiBreakPeriod.Source = risPeriod;
            cbRsiBreakPeriod.SelectedValue = ((int)mData.RsiBreakEntity[0].Time).ToString(); ;
            cbRsiBreakPeriod.BoxStyle = ComboBoxStyle.DropDownList;


            rsiIsBreak.Checked = mData.RsiBreakEntity[0].IsActive;
            txtRsiBreakPeriod.InputText = mData.RsiBreakEntity[0].Period.ToString();
            txtRsiBreakBuy.InputText = mData.RsiBreakEntity[0].BreakBuyValue.ToString();
            txtRsiBreakSell.InputText = mData.RsiBreakEntity[0].BreakSellValue.ToString();

            #endregion



            #region rsi突破进场1

            cbRsiApplyPrice1.Source = dicts;
            cbRsiApplyPrice1.SelectedValue = ((int)mData.RsiBreakEntity[1].Applied_Price).ToString();
            cbRsiApplyPrice1.BoxStyle = ComboBoxStyle.DropDownList;

            cbRsiBreakPeriod1.Source = risPeriod;
            cbRsiBreakPeriod1.SelectedValue = ((int)mData.RsiBreakEntity[1].Time).ToString(); ;
            cbRsiBreakPeriod1.BoxStyle = ComboBoxStyle.DropDownList;


            rsiIsBreak1.Checked = mData.RsiBreakEntity[1].IsActive;
            txtRsiBreakPeriod1.InputText = mData.RsiBreakEntity[1].Period.ToString();
            txtRsiBreakBuy1.InputText = mData.RsiBreakEntity[1].BreakBuyValue.ToString();
            txtRsiBreakSell1.InputText = mData.RsiBreakEntity[1].BreakSellValue.ToString();

            #endregion

        }
        private void btnSave_BtnClick(object sender, EventArgs e)
        {
            SaveBreak1();
            SaveBreak2();
            if (mCallBack != null)
            {
                mCallBack.Invoke(mData);
            }
            this.Close();
        }

        private void SaveBreak1()
        {
            var rsiBreak = new RsiBreakEntity();
            rsiBreak.IsActive = rsiIsBreak1.Checked;
            if (rsiIsBreak1.Checked)
            {
                var overPeriod = txtRsiBreakPeriod1.InputText;
                if (string.IsNullOrEmpty(overPeriod))
                {
                    MessageBox.Show("请填写平均周期");
                }
                else
                {
                    rsiBreak.Period = int.Parse(overPeriod);
                }
                var rsiOverBuyValue = txtRsiBreakBuy1.InputText;


                if (string.IsNullOrWhiteSpace(rsiOverBuyValue))
                {
                    MessageBox.Show("请填写突破多单值");
                }
                else rsiBreak.BreakBuyValue = int.Parse(rsiOverBuyValue);
                var rsiOverSellValue = txtRsiBreakSell1.InputText;


                if (string.IsNullOrWhiteSpace(rsiOverSellValue))
                {
                    MessageBox.Show("请填写突破空单值");
                }
                else rsiBreak.BreakSellValue = int.Parse(rsiOverSellValue);


                Enum.TryParse(cbRsiBreakPeriod1.SelectedValue, out ENUM_TIMEFRAMES t);
                rsiBreak.Time = t;


                Enum.TryParse(cbRsiApplyPrice1.SelectedValue, out ENUM_APPLIED_PRICE rsiOverApply);
                rsiBreak.Applied_Price = rsiOverApply;
            }

            mData.RsiBreakEntity[0] = rsiBreak;
        }

        private void SaveBreak2()
        {
            var rsiBreak = new RsiBreakEntity();
            rsiBreak.IsActive = rsiIsBreak.Checked;
            if (rsiIsBreak.Checked)
            {
                var isBreakPeriod = txtRsiBreakPeriod.InputText;
                if (string.IsNullOrEmpty(isBreakPeriod))
                {
                    MessageBox.Show("请填写平均周期");
                }
                else
                {
                    rsiBreak.Period = int.Parse(isBreakPeriod);
                }
                var rsiBreakBuy = txtRsiBreakBuy.InputText;
                if (string.IsNullOrWhiteSpace(rsiBreakBuy))
                {
                    MessageBox.Show("请填写突破多单值");
                }
                else rsiBreak.BreakBuyValue = int.Parse(rsiBreakBuy);


                var rsiBreakSell = txtRsiBreakSell.InputText;
                if (string.IsNullOrWhiteSpace(rsiBreakSell))
                {
                    MessageBox.Show("请填写突破空单值");
                }
                else rsiBreak.BreakSellValue = int.Parse(rsiBreakSell);


                Enum.TryParse(cbRsiBreakPeriod.SelectedValue, out ENUM_TIMEFRAMES rsiBreakTime);
                rsiBreak.Time = rsiBreakTime;
                Enum.TryParse(cbRsiApplyPrice.SelectedValue, out ENUM_APPLIED_PRICE rsiBreakApply);
                rsiBreak.Applied_Price = rsiBreakApply;

            }
            mData.RsiBreakEntity[1] = rsiBreak;
        }

        private void ucBtnExt2_BtnClick(object sender, EventArgs e)
        {
            this.Close();
        }

        private void groupPanelExt2_Click(object sender, EventArgs e)
        {

        }
    }
}
