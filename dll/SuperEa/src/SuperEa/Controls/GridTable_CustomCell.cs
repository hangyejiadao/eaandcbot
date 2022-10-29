using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using HZH_Controls.Controls;
using SuperEa;
using Common.Entities;
using System.ServiceModel.Dispatcher;

namespace Test.UC {
    public partial class GridTable_CustomCell : UserControl, IDataGridViewCustomCell {
        public event DataGridViewRowCustomEventHandler RowCustomEvent;

        public object DataSource {
            get; set;
        }
        public GridTable_CustomCell() {
            InitializeComponent();
        }



        private void ucBtnExt1_BtnClick(object sender, EventArgs e) {
            if (RowCustomEvent != null) {
                RowCustomEvent(this, new DataGridViewRowCustomEventArgs() { EventName = "Modify" });
            }
            //if (m_object != null)
            //{
            //    HZH_Controls.Forms.FrmTips.ShowTipsSuccess(this.FindForm(),"修改："+m_object.Name);
            //}
            if (DataSource != null) {
                if (DataSource is Strategy strategy) {
                    OpenOrderCondition dialog = new OpenOrderCondition(strategy, null);
                    dialog.ShowDialog();

                }
            }
        }



        public void SetBindSource(object obj, int index) {
            DataSource = obj;
        }

        private void ucBtnExt2_Click(object sender, EventArgs e) {
            if (RowCustomEvent != null) {
                RowCustomEvent(this, new DataGridViewRowCustomEventArgs() { EventName = "Delete" });
            }
            //if (m_object != null)
            //{
            //    HZH_Controls.Forms.FrmTips.ShowTipsSuccess(this.FindForm(), "删除：" + m_object.Name);
            //}
            if (DataSource != null) {

            }
        }
    }
}
