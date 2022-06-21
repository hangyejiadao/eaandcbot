using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

using HZH_Controls.Controls;

namespace TestTable {
    public partial class CustomControl : UserControl,  IDataGridViewCustomCell {
        public event HZH_Controls.Controls.DataGridViewRowCustomEventHandler RowCustomEvent;
        private TestModel m_object = null;
        public object DataSource {
            get {
                return m_object;
            }
        }
        public CustomControl() {
            InitializeComponent();
        }

        public void SetBindSource(object obj, DataGridViewColumnEntity pams) {
            if (obj is TestModel)
                m_object = (TestModel)obj;
        }

        private void ucBtnExt1_BtnClick(object sender, EventArgs e) {

        }
    }
}
