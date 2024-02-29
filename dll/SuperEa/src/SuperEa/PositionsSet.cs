using Common;
using Common.Entities;
using Common.Helper;
using System;
using System.Windows.Forms;

namespace SuperEa
{
    public partial class PositionsSet : Form
    {
        private readonly StrategySummary mData;
        private readonly Action<StrategySummary> mCallBack;
        public PositionsSet(StrategySummary data, Action<StrategySummary> callBack)
        {
            mData = data;
            mCallBack = callBack;
            InitializeComponent();
        }

        public PositionsSet()
        {
            mData = new StrategySummary();
            InitializeComponent();
        }



        private async void ucBtnExt1_BtnClick(object sender, EventArgs e)
        {
            if (txtStopLoss.Text.IsNullOrWhiteSpace())
            {
                MessageBox.Show("止损不能为空");
                return;
            }
            if (txtStopLoss.Text.StringToInt() < 0)
            {
                MessageBox.Show("止损不能小于0");
                return;
            }
            mData.PositionSet.IsFixedPosition = rbIsFixedPosition.Checked;
            mData.PositionSet.IsPercentage = rbIsPercentage.Checked;
            if (mData.PositionSet.IsPercentage)
            {
                mData.PositionSet.PercentageValue = txtPercentage.Text.StringToInt();
                if (txtPercentage.Text.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写固定百分比");
                    return;
                }
                if (mData.PositionSet.PercentageValue > 10)
                {
                    MessageBox.Show("固定百分比不能大于10");
                    return;
                }
            }
            if (mData.PositionSet.IsFixedPosition)
            {
                if (txtFixedPosition.Text.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写固定仓位");
                    return;
                }
                await InteractionHelper.Request("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.ACCOUNTBALANCE(), (res) =>
                {
                    var money = res.StringToDouble();
                    var position = txtFixedPosition.Text.StringToDouble();
                    //if (money > 100) {
                    //    if (position > money / 10000) {
                    //        MessageBox.Show("仓位不能超过总仓位的百分之10%");
                    //        return;
                    //    } else mData.PositionSet.FixedPositionValue = position;
                    //} else {
                    //    if (position > 0.01) {
                    //        MessageBox.Show("本金小于100仓位不能超过0.01");
                    //        return;
                    //    } else mData.PositionSet.FixedPositionValue = position;
                    //}
                    mData.PositionSet.FixedPositionValue = position;
                    mData.ProfitPoint = txtProfitPoint.Text.StringToInt();
                    mData.StopLossPoint = txtStopLoss.Text.StringToInt();
                    if (mCallBack != null)
                    {
                        mCallBack(mData);
                        this.Close();
                    }
                });
            }
            else
            {
                mData.ProfitPoint = txtProfitPoint.Text.StringToInt();
                mData.StopLossPoint = txtStopLoss.Text.StringToInt();
                if (mCallBack != null)
                {
                    mCallBack(mData);
                    this.Close();
                }
            }

        }

        private void PositionsSet_Load(object sender, EventArgs e)
        {
            MaximizeBox = false;
            if (mData.PositionSet.IsFixedPosition)
            {
                rbIsFixedPosition.Checked = true;
                txtFixedPosition.Text = mData.PositionSet.FixedPositionValue.ToString();
            }
            if (mData.PositionSet.IsPercentage)
            {
                rbIsPercentage.Checked = true;
                txtPercentage.Text = mData.PositionSet.PercentageValue.ToString();
            }
            txtStopLoss.Text = mData.StopLossPoint.ToString();
            txtProfitPoint.Text = mData.ProfitPoint.ToString();
        }

        private void UcBtnExt2_BtnClick(object sender, EventArgs e)
        {
            this.Close();
        }

        private async void ucBtnExt3_BtnClickAsync(object sender, EventArgs e)
        {
            if (txtAllTp.Text.IsNullOrWhiteSpace())
            {
                MessageBox.Show("请填写统一止损");
                return;
            }
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.SetAllTp() + "?" + txtAllTp.Text, (res) =>
            {


                //if (money > 100) {
                //    if (position > money / 10000) {
                //        MessageBox.Show("仓位不能超过总仓位的百分之10%");
                //        return;
                //    } else mData.PositionSet.FixedPositionValue = position;
                //} else {
                //    if (position > 0.01) {
                //        MessageBox.Show("本金小于100仓位不能超过0.01");
                //        return;
                //    } else mData.PositionSet.FixedPositionValue = position;
                //}
                mData.ProfitPoint = txtProfitPoint.Text.StringToInt();
                mData.StopLossPoint = txtStopLoss.Text.StringToInt();
                if (mCallBack != null)
                {
                    mCallBack(mData);
                    this.Close();
                }

            });
        }
    }
}
