using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

using Common;

using FlaUI.Core.AutomationElements;
using FlaUI.Core.Conditions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;

namespace SuperEa {
    public partial class TestForm : Form {
        public TestForm() {
            InitializeComponent();
        }

        private void buttonExt1_Click(object sender, EventArgs e) {

            for (int i = 0; i < 10000; i++) {


            //    var d = NotifyHelper.Test();
            //    MessageBox.Show(d);
            //
            }

        }

        private void TestForm_Load(object sender, EventArgs e) {

        }
    }
}
