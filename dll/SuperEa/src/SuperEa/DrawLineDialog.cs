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
                id = BtnEnum.UpBreakBuy,
                el_name = btnUpBreakBuy.Text,
                     
            });
            
        }

        private void btnLine_Click(object sender, System.EventArgs e) {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.DownBreakSell,
                el_name = btnLine.Text,
           
            });
        }

        private void buttonExt4_Click(object sender, System.EventArgs e) {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.UpVirtualBreakSell,
                el_name = buttonExt4.Text,
                
            });
        }

        private void buttonExt3_Click(object sender, System.EventArgs e) {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.DownVirtualBreakBuy,
                el_name = buttonExt3.Text,
            
            });
        }

        private void buttonExt6_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.UpRealBeakTrendLineBuy,
                el_name = buttonExt6.Text,
                
            });
        }

        private void buttonExt5_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.DownRealBreakTrendLineSell,
                el_name = buttonExt5.Text,
                
            });
        }

        private void buttonExt2_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.UpVirtualBreakTrendLineSell,
                el_name = buttonExt2.Text,
              
            });
        }

        private void buttonExt1_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.DownVirtualBreakTrendLineBuy,
                el_name = buttonExt1.Text
            });
        }

        
    }
}
