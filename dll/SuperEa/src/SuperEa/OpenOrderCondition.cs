using System;
using System.Windows.Forms;

using Common.Entities;

namespace SuperEa
{
    public partial class OpenOrderCondition : Form
    {
        private Data mData;
        private Action<Data> mCallBack;
        public OpenOrderCondition(Data data, Action<Data> CallBack)
        {
            InitializeComponent();
            mData = data;
            mCallBack = CallBack;
        }
        public OpenOrderCondition()
        {
            InitializeComponent();
            mData = new Data();
        }

        private void btnMoveAverage_Click(object sender, EventArgs e)
        {
            AvergeLine avergeLine = new AvergeLine();
            avergeLine.ShowDialog();
        }

        private void btnRsi_Click(object sender, EventArgs e)
        {
            RsiForm rsiForm = new RsiForm();
            rsiForm.ShowDialog();
        }

        private void btnLine_Click(object sender, EventArgs e)
        {
            DrawLineDialog drawLineDialog = new DrawLineDialog();
            drawLineDialog.Show();
        }

        private void buttonExt1_Click(object sender, EventArgs e)
        {

        }
    }
}
