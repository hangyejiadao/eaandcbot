using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

using Common.Helper;

using MtApi5;

namespace SuperEa {
    public partial class RsiForm : Form {
        public RsiForm() {
            InitializeComponent();
        }


        private void RsiForm_Load(object sender, EventArgs e) {
            var dicts = EnumHelper.ConverEnumToKeyPair(typeof(ENUM_APPLIED_PRICE)).ToList();
            cbRsiApplyPrice.Source = dicts;
            cbRsiApplyPrice.SelectedIndex = 0;
            cbRsiApplyPrice.BoxStyle = ComboBoxStyle.DropDownList;
        }

        private void groupPanelExt2_Click(object sender, EventArgs e) {

        }
    }
}
