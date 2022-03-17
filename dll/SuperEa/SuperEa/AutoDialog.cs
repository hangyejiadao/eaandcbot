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

namespace SuperEa {
    public partial class AutoDialog : Form {
        private LogHelper logHelper;
        public AutoDialog(LogHelper mLog) {
           logHelper = mLog;   
        }
        public bool IsOpen { get; set; } = false;
        public AutoDialog() {            
            InitializeComponent();
            IsOpen = false;
        }
        protected override void OnClosed(EventArgs e) {
            IsOpen = false;
            base.OnClosed(e);
        } 
        private void uiButton1_Click(object sender, EventArgs e) {
            OpenOrderCondition openOrderCondition = new OpenOrderCondition();
            openOrderCondition.ShowDialog();
        }

        private void IsOpenOrder_ValueChanged(object sender, bool value) {
            
        }

        private void AutoDialog_Load(object sender, EventArgs e) {

        }
    }
}
