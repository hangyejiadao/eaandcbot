using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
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
