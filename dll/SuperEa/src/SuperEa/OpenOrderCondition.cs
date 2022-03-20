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
            Action<Data> macallback = (data) =>
            {
                mData = data;
            };
            AvergeLine avergeLine = new AvergeLine(mData, macallback);           
            avergeLine.ShowDialog();
        }

        private void btnRsi_Click(object sender, EventArgs e)
        {
            Action<Data> callBack = (_data) =>
            {
                mData = _data;
            };
            RsiForm rsiForm = new RsiForm(mData,callBack);
            rsiForm.ShowDialog();
        }

        private void btnLine_Click(object sender, EventArgs e)
        {
            DrawLineDialog drawLineDialog = new DrawLineDialog();
            drawLineDialog.Show();
        }

        private void buttonExt1_Click(object sender, EventArgs e)
        {
            Action<Data> callBack = (_data) =>
            {
                mData = _data;
            };
            Macd rsiForm = new Macd(mData, callBack);
            rsiForm.ShowDialog();
        }
    }
}
