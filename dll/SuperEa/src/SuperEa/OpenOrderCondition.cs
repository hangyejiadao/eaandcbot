using Common.Entities;
using Common.Helper;
using Common.Share.Model.Enums;
using HZH_Controls.Controls;
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SuperEa
{
    public partial class OpenOrderCondition : Form
    {
        private Strategy mData;
        private Action<Strategy> mCallBack;
        public OpenOrderCondition(Strategy data, Action<Strategy> CallBack)
        {
            InitializeComponent();
            mData = data;
            mCallBack = CallBack;
            Init(data);
        }
        public OpenOrderCondition()
        {
            InitializeComponent();
            mData = new Strategy();
            Init(mData);
        }



        private void Init(Strategy strategy)
        {
            txtStrategyName.Text = strategy.StrategyName;
            switchActive.Checked = strategy.IsActive;
            MaximizeBox = false;
            SetBtnRsiColor();
            SetBtnMaColor();
            SetBtnMacdColor();
            var keyPaires = EnumHelper.ConverEnumToKeyPair(typeof(TradeFrequencyEnum));
            cbxTradeFrequency.Source = keyPaires.ToList();
            cbxTradeFrequency.SelectedValue = ((int)mData.TradeFrequency).ToString();
            if (mData.OrderType == OrderTypeEnum.Buy)
            {
                ucRadioButton1.Checked = true;
            }
            else if (mData.OrderType == OrderTypeEnum.Sell)
            {
                ucRadioButton2.Checked = true;
            }
            this.sbCloseNotSame.Checked = mData.CloseReverseOrder;
        }



        private void btnMoveAverage_Click(object sender, EventArgs e)
        {
            Action<Strategy> macallback = (data) =>
            {
                mData = data;
                SetBtnMaColor();
                //if (mCallBack != null) {
                //    mCallBack(mData);
                //}
            };
            AvergeLine avergeLine = new AvergeLine(mData, macallback);
            avergeLine.ShowDialog();
        }

        private void btnRsi_Click(object sender, EventArgs e)
        {
            Action<Strategy> RsiCallBack = (_data) =>
            {
                mData = _data;
                SetBtnRsiColor();
                //if (mCallBack != null) {
                //    mCallBack(mData);

                //}
            };
            RsiForm rsiForm = new RsiForm(mData, RsiCallBack);
            rsiForm.ShowDialog();
        }

        private void btnLine_Click(object sender, EventArgs e)
        {

            Action<Strategy> callBack = (_data) =>
            {
                mData = _data;
                //if (mCallBack != null) {
                //    mCallBack(mData);

                //}
            };
            DrawLineDialog drawLineDialog = new DrawLineDialog(mData, callBack);
            drawLineDialog.Show();
        }

        private void buttonExt1_Click(object sender, EventArgs e)
        {
            Action<Strategy> callBack = (_data) =>
            {
                mData = _data;
                SetBtnMacdColor();
                //if (mCallBack != null) {
                //    mCallBack(mData);
                //}
            };
            Macd rsiForm = new Macd(mData, callBack);
            rsiForm.ShowDialog();
        }


        private void SetBtnRsiColor()
        {
            if (mData.RsiBreakEntity.Any(x => x.IsActive))
            {
                btnRsi.BackColor = Color.Red;
            }
            else
            {
                btnRsi.BackColor = Color.Gray;
            }
        }


        private void SetBtnMaColor()
        {
            var isArrage = mData.MaArrangeEntity.Any(t => t.IsActive);
            var isCross = mData.MaCrossEntity.Any(t => t.IsActive);
            if (isArrage || isCross)
                btnMoveAverage.BackColor = Color.Red;
            else btnMoveAverage.BackColor = Color.Gray;
        }


        private void SetBtnMacdColor()
        {
            var isArrage = mData.MacdCrossEntities.Any(t => t.IsActive);
            var isCross = mData.MacdZeroEntities.Any(t => t.IsActive);
            if (isArrage || isCross)
                btnMacd.BackColor = Color.Red;
            else btnMacd.BackColor = Color.Gray;
        }


        private void OpenOrderCondition_Load(object sender, EventArgs e)
        {


        }

        private void cbxTradeFrequency_SelectedChangedEvent(object sender, EventArgs e)
        {
            mData.TradeFrequency = (sender as UCCombox).SelectedValue.StringToEnum<TradeFrequencyEnum>();
        }

        private void groupPanelExt3_Click(object sender, EventArgs e)
        {

        }

        private void groupPanelExt2_Click(object sender, EventArgs e)
        {

        }

        private void buttonExt1_Click_1(object sender, EventArgs e)
        {
            mData.StrategyName = txtStrategyName.Text;
            if (mCallBack != null)
            {
                mCallBack(mData);
            }
            this.Close();
        }

        private void ucRadioButton1_CheckedChangeEvent(object sender, EventArgs e)
        {
            if (ucRadioButton1.Checked)
            {
                mData.OrderType = OrderTypeEnum.Buy;

            }

        }

        private void ucRadioButton2_CheckedChangeEvent(object sender, EventArgs e)
        {
            if (ucRadioButton2.Checked)
            {
                mData.OrderType = OrderTypeEnum.Sell;
            }
        }

        private void switchActive_CheckedChanged(object sender, WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventArgs e)
        {
            mData.IsActive = this.switchActive.Checked;
        }

        private void sbCloseNotSame_CheckedChanged(object sender, WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventArgs e)
        {
            mData.CloseReverseOrder = this.sbCloseNotSame.Checked;
        }
    }
}
