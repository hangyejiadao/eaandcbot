using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

using Common;

using Newtonsoft.Json;

namespace SuperEa {
    public partial class OpenOrderDialog : Form {
        public OpenOrderDialog() {
            InitializeComponent();
        }

        private async void btnBuy_BtnClick(object sender, EventArgs e) {
            await InteractionHelper.Request(StringConsts.LocalHost()+InteractionHelper.GetPort(), StringConsts.Buy(), res => {
                
            });
        }

        private async void btnSell_BtnClickAsync(object sender, EventArgs e) {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.Sell(), res => {

            });
        }

        private async void buttonExt2_Click(object sender, EventArgs e) {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.CloseAllBuyOrder(), res => {

            });
        }

        private async void buttonExt3_Click(object sender, EventArgs e) {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.CloseAllSellOrder(), res => {

            });
        }

        private async void buttonExt4_Click(object sender, EventArgs e) {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.CloseAllOrder(), res => {

            });
        }

        private void OpenOrderDialog_Load(object sender, EventArgs e) {

        }
    }
}
