using HZH_Controls.Controls;
using System.Windows.Forms;

namespace TestTable
{
    public partial class CustomControl1 : UserControl, IDataGridViewCustomCell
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
        public CustomControl1()
        {
            InitializeComponent();
        }

        public void SetBindSource(object obj, int index)
        {
            if (obj is TestModel)
                m_object = (TestModel)obj;
        }




    }
}
