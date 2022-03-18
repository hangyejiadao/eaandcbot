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
                form_name = this.Name,
                id = GuiEventType.ClickOnElement,
                el_name = btnUpBreakBuy.Name,
                lparam = (long)BtnEnum.UpBreakBuy,             
            });
            
        }

        private void btnLine_Click(object sender, System.EventArgs e) {

        }

        private void buttonExt4_Click(object sender, System.EventArgs e) {

        }

        private void buttonExt3_Click(object sender, System.EventArgs e) {

        }
    }
}
