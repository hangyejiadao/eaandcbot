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

using SuperEa.Entities;

namespace SuperEa {
    public partial class AutoDialog : Form {
        public bool IsOpen { get; set; } = false;
        private Data data { get; set; }
        public AutoDialog(Data mData) {
            InitializeComponent();
            IsOpen = false;
            data= mData;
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


            LogHelper log = new LogHelper(@"D:\MetaTrader 5\MQL5\Experts\mql5\SuperEa", typeof(AutoDialog));
            log.Error("adfadsf");

        }
    }
}
