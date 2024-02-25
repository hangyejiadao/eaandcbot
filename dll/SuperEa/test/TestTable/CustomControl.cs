using HZH_Controls.Controls;
using System;
using System.Windows.Forms;

namespace TestTable
{
    public partial class CustomControl : UserControl, IDataGridViewCustomCell
    {
        public event HZH_Controls.Controls.DataGridViewRowCustomEventHandler RowCustomEvent;
        private TestModel m_object = null;
        public object DataSource
        {
            get
            {
                return m_object;
            }
        }
        public CustomControl()
        {
            InitializeComponent();
        }

        public void SetBindSource(object obj, int index)
        {
            if (obj is TestModel)
                m_object = (TestModel)obj;
        }

        private void ucBtnExt1_BtnClick(object sender, EventArgs e)
        {

        }
    }
}
