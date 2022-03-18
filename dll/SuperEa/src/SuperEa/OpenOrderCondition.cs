using System;
using System.Windows.Forms;

using Common.Entities;

namespace SuperEa {
    public partial class OpenOrderCondition : Form { 
        private Data mData;
        private Action<Data> mCallBack;
        public OpenOrderCondition(Data data, Action<Data> CallBack) {
            InitializeComponent();
            mData = data;
            mCallBack = CallBack;
        }
        public OpenOrderCondition() {
            InitializeComponent();
            mData = new Data();
        }
         
        private void btnMoveAverage_Click(object sender, EventArgs e) {

        }

        private void btnRsi_Click(object sender, EventArgs e) {
            RsiForm rsiForm = new RsiForm();
            rsiForm.ShowDialog();
        }
    }
}
