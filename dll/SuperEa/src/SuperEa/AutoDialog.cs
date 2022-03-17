using SuperEa.Entities;

using System;
using System.Windows.Forms;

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
            mData=new Data();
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

        }

        private void buttonExt8_Click(object sender, EventArgs e)
        {

        }
    }
}
