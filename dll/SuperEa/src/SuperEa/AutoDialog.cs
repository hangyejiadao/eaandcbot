using System;
using System.Windows.Forms;

using Common.Entities;
using Common.Helper;

namespace SuperEa
{
    public partial class AutoDialog : Form
    {
        public Data mData;

        public AutoDialog(Data data)
        {
            mData = data;
            InitializeComponent();
        }
        public AutoDialog()
        {
            mData = new Data();
            InitializeComponent();
        }

        #region 隐藏关闭按钮的代码
        private const int CP_NOCLOSE_BUTTON = 0x200;
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams myCp = base.CreateParams;
                myCp.ClassStyle = myCp.ClassStyle | CP_NOCLOSE_BUTTON;
                return myCp;
            }
        }
        # endregion

        private void switchExt3_CheckedChanged(object sender, WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventArgs e)
        {
            mData.IsOpenBuy = e.Checked;
        }

        private void buttonExt1_Click(object sender, EventArgs e)
        {
            //仓位设置
        }

        private void buttonExt8_Click(object sender, EventArgs e)
        {
            //条件开仓 
            Action<Data> CallBack = (data) =>
            {
                mData = data;
            }; 
            OpenOrderCondition openOrderCondition = new OpenOrderCondition(mData,CallBack);
            openOrderCondition.ShowDialog();
        }

        private void isOpenSell_CheckedChanged(object sender, WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventArgs e)
        {
            mData.IsOpenSell = e.Checked;
        }

        private void isCloseBuy_CheckedChanged(object sender, WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventArgs e)
        {
            mData.IsCloseBuy = e.Checked;
        }

        private void isCloseSell_CheckedChanged(object sender, WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventArgs e)
        {
            mData.IsCloseSell = e.Checked;
        }

        private void btnSaveConfig_Click(object sender, EventArgs e)
        {

        }

        private void buttonExt1_Click_1(object sender, EventArgs e)
        {

        }

        private void AutoDialog_Load(object sender, EventArgs e)
        {
            string path = AppDomain.CurrentDomain.BaseDirectory;
            MessageBox.Show(path);
        }




    }
}
