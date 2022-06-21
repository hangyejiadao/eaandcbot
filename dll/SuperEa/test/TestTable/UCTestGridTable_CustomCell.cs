using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using TestTable;
using HZH_Controls.Controls;

namespace Test.UC
{
    public partial class UCTestGridTable_CustomCell : UserControl, HZH_Controls.Controls.IDataGridViewCustomCell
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
        public UCTestGridTable_CustomCell()
        {
            InitializeComponent();
        }

        public void SetBindSource(object obj, DataGridViewColumnEntity pams)
        {
            if (obj is TestModel)
                m_object = (TestModel)obj;
        }

        private void ucBtnExt1_BtnClick(object sender, EventArgs e)
        {
            
            //if (m_object != null)
            //{
            //    HZH_Controls.Forms.FrmTips.ShowTipsSuccess(this.FindForm(),"修改："+m_object.Name);
            //}
        }

        private void UCTestGridTable_CustomCell_Load(object sender, EventArgs e) {

        }
    }
}
