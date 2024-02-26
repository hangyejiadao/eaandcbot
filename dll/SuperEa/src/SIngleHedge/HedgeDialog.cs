using System;
using System.Windows.Forms;

namespace SIngleHedge
{
    public partial class HedgeDialog : Form
    {
        public HedgeDialog()
        {
            InitializeComponent();
        }

        private void buttonExt1_Click(object sender, EventArgs e)
        {
            OpenPositionDialog _dia = new OpenPositionDialog();
            if (_dia != null)
            {
                _dia.Show();
            }
        }

        private void buttonExt2_Click(object sender, EventArgs e)
        {

        }
    }
}
