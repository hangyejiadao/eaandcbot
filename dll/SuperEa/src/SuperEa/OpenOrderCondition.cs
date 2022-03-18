using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SuperEa {
    public partial class OpenOrderCondition : Form {
        public OpenOrderCondition() {
            InitializeComponent();
        }

        private void btnMoveAverage_Click(object sender, EventArgs e) {

        }

        private void btnRsi_Click(object sender, EventArgs e) {
            RsiForm rsiForm = new RsiForm();
            rsiForm.ShowDialog();
        }
    }
}
