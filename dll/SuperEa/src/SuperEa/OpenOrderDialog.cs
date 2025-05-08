using Common;
using Common.Helper;

using System;
using System.Windows.Forms;

namespace SuperEa
{
    public partial class OpenOrderDialog : Form
    {
        public OpenOrderDialog()
        {
            InitializeComponent();
        }

        private async void btnBuy_BtnClick(object sender, EventArgs e)
        {
            if (txtHangqing.Text.IsNullOrWhiteSpace())
            {
                MessageBox.Show("行情分析不能为空");
                return;
            }
            if (txtYinkuibi.Text.IsNullOrWhiteSpace())
            {
                MessageBox.Show("盈亏比分析不能为空");
                return;
            }
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.Buy(), res =>
            {
                txtYinkuibi.Text = "";
                txtHangqing.Text = "";
            });
        }

        private async void btnSell_BtnClickAsync(object sender, EventArgs e)
        {
            if (txtHangqing.Text.IsNullOrWhiteSpace())
            {
                MessageBox.Show("行情分析不能为空");
                return;
            }
            if (txtYinkuibi.Text.IsNullOrWhiteSpace())
            {
                MessageBox.Show("盈亏比分析不能为空");
                return;
            }
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.Sell(), res =>
            {
                txtYinkuibi.Text = "";
                txtHangqing.Text = "";
            });
        }

        private async void buttonExt2_Click(object sender, EventArgs e)
        {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.CloseAllBuyOrder(), res =>
            {

            });
        }

        private async void buttonExt3_Click(object sender, EventArgs e)
        {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.CloseAllSellOrder(), res =>
            {

            });
        }

        private async void buttonExt4_Click(object sender, EventArgs e)
        {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.CloseAllOrder(), res =>
            {

            });
        }

        private void OpenOrderDialog_Load(object sender, EventArgs e)
        {

        }

        private void groupPanelExt1_Click(object sender, EventArgs e)
        {

        }

        private async void btnGuaBuy_Click(object sender, EventArgs e)
        {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.GuaBuy()+"?"+txtGuaStartPrice.Text, res =>
            {

            });
        }

        private async void txtGuaSell_Click(object sender, EventArgs e)
        {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.GuaSell() + "?" + txtGuaStartPrice.Text, res =>
            {

            });
        }
    }
}
