using System;
using System.Threading.Tasks;
using System.Windows.Forms;

using Common;
using Common.Entities;
using Common.Share.Model.Enums;

using Newtonsoft.Json;

namespace SuperEa {
    public partial class DrawLineDialog : Form {
        private Strategy mData;
        public DrawLineDialog(Strategy _data) {
            InitializeComponent();
            mData = _data;
        }
        /// <summary>
        /// 上实破多单
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void btnMoveAverage_ClickAsync(object sender, System.EventArgs e) {
            var json = JsonConvert.SerializeObject(new LineDto() {
                StrategyId = mData.Id.ToString()
            });
            await InteractionHelper.Request("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.UpBreakBuy() + "?" + json, (res) => {
                Console.WriteLine(res);
                MessageBox.Show(res);
            });
        }

        private void btnLine_Click(object sender, System.EventArgs e) {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent() {
                form_name = this.Text,
                id = BtnEnum.DownRealBreakSell,
                el_name = btnLine.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });
        }

        private void buttonExt4_Click(object sender, System.EventArgs e) {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent() {
                form_name = this.Text,
                id = BtnEnum.UpVirtualBreakSell,
                el_name = buttonExt4.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });
        }

        private void buttonExt3_Click(object sender, System.EventArgs e) {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent() {
                form_name = this.Text,
                id = BtnEnum.DownVirtualBreakBuy,
                el_name = buttonExt3.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });
        }

        private void buttonExt6_Click(object sender, System.EventArgs e) {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent() {
                form_name = this.Text,
                id = BtnEnum.UpRealBeakTrendLineBuy,
                el_name = buttonExt6.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });
        }

        private void buttonExt5_Click(object sender, System.EventArgs e) {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent() {
                form_name = this.Text,
                id = BtnEnum.DownRealBreakTrendLineSell,
                el_name = buttonExt5.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });
        }

        private void buttonExt2_Click(object sender, System.EventArgs e) {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent() {
                form_name = this.Text,
                id = BtnEnum.UpVirtualBreakTrendLineSell,
                el_name = buttonExt2.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });
        }

        private void buttonExt1_Click(object sender, System.EventArgs e) {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent() {
                form_name = this.Text,
                id = BtnEnum.DownVirtualBreakTrendLineBuy,
                el_name = buttonExt1.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });
        }

        private void DrawLineDialog_Load(object sender, System.EventArgs e) {
            MaximizeBox = false;
        }

        private void groupPanelExt2_Click(object sender, System.EventArgs e) {

        }
    }

    public class LineDto {
        public string StrategyId { get; set; }
    }
}
