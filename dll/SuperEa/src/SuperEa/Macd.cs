using Common.Entities;
using Common.Helper;
using MtApi5;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace SuperEa
{
    public partial class Macd : Form
    {
        private Strategy mData;

        private Action<Strategy> callBack;

        public Macd(Strategy _data, Action<Strategy> _callBack)
        {
            mData = _data;
            callBack = _callBack;
            InitializeComponent();
        }



        public Macd()
        {
            InitializeComponent();
        }

        private void Macd_Load(object sender, EventArgs e)
        {
            MaximizeBox = false;
            var time = EnumHelper.ConverEnumToKeyPair(typeof(ENUM_TIMEFRAMES)).ToList();
            var prices = EnumHelper.ConverEnumToKeyPair(typeof(ENUM_APPLIED_PRICE)).ToList();
            MacdCrossLoadData(time, prices);
            MacdCrossLoadData1(time, prices);
            MacdZeroLoadData(time, prices);
            MacdZeroLoadData1(time, prices);

        }

        private void btnCancle_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void buttonExt1_Click(object sender, EventArgs e)
        {
            #region macd交叉
            MacdCross1();
            #endregion
            #region macd交叉 
            MacdCross2();
            #endregion 
            #region macd0轴
            MacdZero();
            #endregion 
            #region macd0轴 
            MacdZero1();
            #endregion
            if (callBack != null)
            {
                callBack.Invoke(mData);
                this.Close();
            }
        }
        void MacdCross1()
        {
            var macdEntity = mData.MacdCrossEntities[0];
            macdEntity.IsActive = isMacdCrossActive.Checked;
            if (macdEntity.IsActive)
            {
                if (txtSlowEmaPeriod.InputText.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写Macd交叉1慢速EMA");
                }
                else macdEntity.SLOW_EMA_PERIOD = txtSlowEmaPeriod.InputText.StringToInt();

                if (txtFastEmaPeriod.InputText.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写Macd交叉1快速EMA");
                }
                else macdEntity.Fast_EMA_PERIOD = txtFastEmaPeriod.InputText.StringToInt();

                if (txtSignalPeriod.InputText.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写Macd交叉1  Macd SMA");
                }
                else macdEntity.MACD_SMA = txtSignalPeriod.InputText.StringToInt();
                macdEntity.Applied_Price = cbxMacdApplyPrice.SelectedValue.ToString().StringToEnum<ENUM_APPLIED_PRICE>();
                macdEntity.Time = cbxMacdCrossTime.SelectedValue.ToString().StringToEnum<ENUM_TIMEFRAMES>();
            }

        }



        void MacdCrossLoadData(IList<KeyValuePair<string, string>> time, IList<KeyValuePair<string, string>> prices)
        {

            var macdEntity = mData.MacdCrossEntities[0];
            isMacdCrossActive.Checked = macdEntity.IsActive;
            txtSlowEmaPeriod.InputText = macdEntity.SLOW_EMA_PERIOD.ToString();
            txtFastEmaPeriod.InputText = macdEntity.Fast_EMA_PERIOD.ToString();
            txtSignalPeriod.InputText = macdEntity.MACD_SMA.ToString();



            cbxMacdApplyPrice.Source = prices.ToList();
            cbxMacdApplyPrice.SelectedValue = ((int)macdEntity.Applied_Price).ToString();
            cbxMacdApplyPrice.BoxStyle = ComboBoxStyle.DropDownList;



            cbxMacdCrossTime.Source = time.ToList();
            cbxMacdCrossTime.SelectedValue = ((int)macdEntity.Time).ToString();
            cbxMacdCrossTime.BoxStyle = ComboBoxStyle.DropDownList;





        }






        void MacdCross2()
        {
            var macdEntity = mData.MacdCrossEntities[1];
            macdEntity.IsActive = isMacdCrossActive1.Checked;
            if (macdEntity.IsActive)
            {
                if (txtSlowEmaPeriod1.InputText.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写Macd交叉1慢速EMA");
                }
                else macdEntity.SLOW_EMA_PERIOD = txtSlowEmaPeriod1.InputText.StringToInt();

                if (txtFastEmaPeriod1.InputText.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写Macd交叉1快速EMA");
                }
                else macdEntity.Fast_EMA_PERIOD = txtFastEmaPeriod1.InputText.StringToInt();

                if (txtSignalPeriod1.InputText.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写Macd交叉1  Macd SMA");
                }
                else macdEntity.MACD_SMA = txtSignalPeriod1.InputText.StringToInt();
                macdEntity.Applied_Price = cbxMacdApplyPrice1.SelectedValue.ToString().StringToEnum<ENUM_APPLIED_PRICE>();
                macdEntity.Time = cbxMacdCrossTime1.SelectedValue.ToString().StringToEnum<ENUM_TIMEFRAMES>();
            }
        }


        void MacdCrossLoadData1(IList<KeyValuePair<string, string>> time, IList<KeyValuePair<string, string>> prices)
        {
            var macdEntity = mData.MacdCrossEntities[1];
            isMacdCrossActive1.Checked = macdEntity.IsActive;
            txtSlowEmaPeriod1.InputText = macdEntity.SLOW_EMA_PERIOD.ToString();
            txtFastEmaPeriod1.InputText = macdEntity.Fast_EMA_PERIOD.ToString();
            txtSignalPeriod1.InputText = macdEntity.MACD_SMA.ToString();
            //cbxMacdApplyPrice1.SelectedValue = macdEntity.Applied_Price.ToString();



            cbxMacdApplyPrice1.Source = prices.ToList();
            cbxMacdApplyPrice1.SelectedValue = ((int)macdEntity.Applied_Price).ToString();
            cbxMacdApplyPrice1.BoxStyle = ComboBoxStyle.DropDownList;



            cbxMacdCrossTime1.Source = time.ToList();
            cbxMacdCrossTime1.SelectedValue = ((int)macdEntity.Time).ToString();
            cbxMacdCrossTime1.BoxStyle = ComboBoxStyle.DropDownList;



        }




        void MacdZero()
        {
            var macdEntity = mData.MacdZeroEntities[0];
            macdEntity.IsActive = isMacdZeroActive.Checked;
            if (macdEntity.IsActive)
            {
                if (txtSlowEmaPeriod2.InputText.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写Macd0轴1慢速EMA");
                }
                else macdEntity.SLOW_EMA_PERIOD = txtSlowEmaPeriod2.InputText.StringToInt();

                if (txtFastEmaPeriod2.InputText.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写Macd0轴1快速EMA");
                }
                else macdEntity.Fast_EMA_PERIOD = txtFastEmaPeriod2.InputText.StringToInt();

                if (txtSignalPeriod2.InputText.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写Macd0轴1 Macd SMA");
                }
                else macdEntity.MACD_SMA = txtSignalPeriod2.InputText.StringToInt();
                macdEntity.Applied_Price = cbxMacdApplyPrice2.SelectedValue.ToString().StringToEnum<ENUM_APPLIED_PRICE>();
                macdEntity.Time = cbxMacdTime2.SelectedValue.ToString().StringToEnum<ENUM_TIMEFRAMES>();
            }
        }



        void MacdZeroLoadData(IList<KeyValuePair<string, string>> time, IList<KeyValuePair<string, string>> prices)
        {
            var macdEntity = mData.MacdZeroEntities[0];
            isMacdZeroActive.Checked = macdEntity.IsActive;
            txtSlowEmaPeriod2.InputText = macdEntity.SLOW_EMA_PERIOD.ToString();
            txtFastEmaPeriod2.InputText = macdEntity.Fast_EMA_PERIOD.ToString();
            txtSignalPeriod2.InputText = macdEntity.MACD_SMA.ToString();






            cbxMacdApplyPrice2.Source = prices.ToList();
            cbxMacdApplyPrice2.SelectedValue = ((int)macdEntity.Applied_Price).ToString();
            cbxMacdApplyPrice2.BoxStyle = ComboBoxStyle.DropDownList;



            cbxMacdTime2.Source = time.ToList();
            cbxMacdTime2.SelectedValue = ((int)macdEntity.Time).ToString();
            cbxMacdTime2.BoxStyle = ComboBoxStyle.DropDownList;



        }
        void MacdZeroLoadData1(IList<KeyValuePair<string, string>> time, IList<KeyValuePair<string, string>> prices)
        {
            var macdEntity = mData.MacdZeroEntities[1];
            isMacdZeroActive1.Checked = macdEntity.IsActive;
            txtSlowEmaPeriod3.InputText = macdEntity.SLOW_EMA_PERIOD.ToString();
            txtFastEmaPeriod3.InputText = macdEntity.Fast_EMA_PERIOD.ToString();
            txtSignalPeriod3.InputText = macdEntity.MACD_SMA.ToString();



            cbxMacdApplyPrice3.Source = prices.ToList();
            cbxMacdApplyPrice3.SelectedValue = ((int)macdEntity.Applied_Price).ToString();
            cbxMacdApplyPrice3.BoxStyle = ComboBoxStyle.DropDownList;

            cbxMacdTime3.Source = time.ToList();
            cbxMacdTime3.SelectedValue = ((int)macdEntity.Time).ToString();
            cbxMacdTime3.BoxStyle = ComboBoxStyle.DropDownList;



        }


        void MacdZero1()
        {
            var macdEntity = mData.MacdZeroEntities[1];
            macdEntity.IsActive = isMacdZeroActive1.Checked;
            if (macdEntity.IsActive)
            {
                if (txtSlowEmaPeriod3.InputText.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写Macd0轴1慢速EMA");
                }
                else macdEntity.SLOW_EMA_PERIOD = txtSlowEmaPeriod3.InputText.StringToInt();

                if (txtFastEmaPeriod3.InputText.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写Macd0轴1快速EMA");
                }
                else macdEntity.Fast_EMA_PERIOD = txtFastEmaPeriod3.InputText.StringToInt();

                if (txtSignalPeriod3.InputText.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写Macd0轴1 Macd SMA");
                }
                else macdEntity.MACD_SMA = txtSignalPeriod3.InputText.StringToInt();
                macdEntity.Applied_Price = cbxMacdApplyPrice3.SelectedValue.ToString().StringToEnum<ENUM_APPLIED_PRICE>();
                macdEntity.Time = cbxMacdTime3.SelectedValue.ToString().StringToEnum<ENUM_TIMEFRAMES>();
            }
        }

        private void groupPanelExt3_Click(object sender, EventArgs e)
        {

        }

        private void groupPanelExt4_Click(object sender, EventArgs e)
        {

        }

        private void label13_Click(object sender, EventArgs e)
        {

        }

        private void groupPanelExt1_Click(object sender, EventArgs e)
        {

        }

        private void cbxMacdCrossTime_SelectedChangedEvent(object sender, EventArgs e)
        {

        }

        private void cbxMacdApplyPrice3_SelectedChangedEvent(object sender, EventArgs e)
        {

        }
    }
}
