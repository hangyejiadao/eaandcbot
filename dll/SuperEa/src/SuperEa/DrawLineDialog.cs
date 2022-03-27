using Common;
using Common.Entities;
using Common.Share.Model.Enums;

using Newtonsoft.Json;

using System.Windows.Forms;

namespace SuperEa
{
    public partial class DrawLineDialog : Form
    {
        private Data mData;
        public DrawLineDialog(Data _data)
        {
            InitializeComponent();
            mData = _data;
        }

        private void btnMoveAverage_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.UpRealBreakBuy,
                el_name = btnUpBreakBuy.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });

        }

        private void btnLine_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.DownRealBreakSell,
                el_name = btnLine.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });
        }

        private void buttonExt4_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.UpVirtualBreakSell,
                el_name = buttonExt4.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });
        }

        private void buttonExt3_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.DownVirtualBreakBuy,
                el_name = buttonExt3.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });
        }

        private void buttonExt6_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.UpRealBeakTrendLineBuy,
                el_name = buttonExt6.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });
        }

        private void buttonExt5_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.DownRealBreakTrendLineSell,
                el_name = buttonExt5.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });
        }

        private void buttonExt2_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.UpVirtualBreakTrendLineSell,
                el_name = buttonExt2.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });
        }

        private void buttonExt1_Click(object sender, System.EventArgs e)
        {
            GuiEventSys.Equeue(new Common.Share.Model.GuiEvent()
            {
                form_name = this.Text,
                id = BtnEnum.DownVirtualBreakTrendLineBuy,
                el_name = buttonExt1.Text,
                sparam = JsonConvert.SerializeObject(mData)
            });
        }

        private void DrawLineDialog_Load(object sender, System.EventArgs e)
        {
            MaximizeBox = false;
        }
    }
}
