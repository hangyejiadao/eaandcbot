using Common;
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
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.Buy(), res =>
            {

            });
        }

        private async void btnSell_BtnClickAsync(object sender, EventArgs e)
        {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.Sell(), res =>
            {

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
    }
}
