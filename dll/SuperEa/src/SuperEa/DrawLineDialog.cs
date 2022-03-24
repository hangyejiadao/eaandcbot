using System.Windows.Forms;

using Common;
using Common.Share.Model.Enums;

namespace SuperEa {
    public partial class DrawLineDialog : Form {
        public DrawLineDialog() {
            InitializeComponent();
        }

        private void btnMoveAverage_Click(object sender, System.EventArgs e) {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent() {
                form_name = this.Text,
                id = GuiEventType.ClickOnElement,
                el_name = btnUpBreakBuy.Text,
                lparam = (long)BtnEnum.UpBreakBuy,             
            });
            
        }

        private void btnLine_Click(object sender, System.EventArgs e) {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = GuiEventType.ClickOnElement,
                el_name = btnLine.Text,
                lparam = (long)BtnEnum.DownBreakSell,
            });
        }

        private void buttonExt4_Click(object sender, System.EventArgs e) {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = GuiEventType.ClickOnElement,
                el_name = buttonExt4.Text,
                lparam = (long)BtnEnum.UpVirtualBreakSell,
            });
        }

        private void buttonExt3_Click(object sender, System.EventArgs e) {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = GuiEventType.ClickOnElement,
                el_name = buttonExt3.Text,
                lparam = (long)BtnEnum.DownVirtualBreakBuy,
            });
        }

        private void buttonExt6_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = GuiEventType.ClickOnElement,
                el_name = buttonExt6.Text,
                lparam = (long)BtnEnum.UpRealBeakTrendLineBuy,
            });
        }

        private void buttonExt5_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = GuiEventType.ClickOnElement,
                el_name = buttonExt5.Text,
                lparam = (long)BtnEnum.DownRealBreakTrendLineSell,
            });
        }

        private void buttonExt2_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = GuiEventType.ClickOnElement,
                el_name = buttonExt2.Text,
                lparam = (long)BtnEnum.UpVirtualBreakTrendLineSell,
            });
        }

        private void buttonExt1_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = GuiEventType.ClickOnElement,
                el_name = buttonExt1.Text,
                lparam = (long)BtnEnum.DownVirtualBreakTrendLineBuy,
            });
        }

        
    }
}
