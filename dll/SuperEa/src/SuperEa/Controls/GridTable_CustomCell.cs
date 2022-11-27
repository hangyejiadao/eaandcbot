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
                RowCustomEvent(DataSource, new DataGridViewRowCustomEventArgs() { EventName = "Modify" });
            } 
        }
         

        public void SetBindSource(object obj, int index) {
            DataSource = obj;
            if (obj != null) {
                if (obj is Strategy mStrategy) {
                    switchActive.Checked = mStrategy.IsActive; 
                }
            }
        }

        private void ucBtnExt2_Click(object sender, EventArgs e) {
            if (RowCustomEvent != null) {
                RowCustomEvent(DataSource, new DataGridViewRowCustomEventArgs() { EventName = "Delete" });
            } 
            if (DataSource != null) {

            }
        }

        private void switchActive_CheckedChanged(object sender, EventArgs e) {
            if (DataSource != null && DataSource is Strategy strategy) {
                strategy.IsActive = switchActive.Checked;
            }
        }
    }
}
