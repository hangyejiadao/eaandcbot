using Common.Entities;
using HZH_Controls.Controls;
using System;
using System.Windows.Forms;

namespace Test.UC
{
    public partial class GridTable_CustomCell : UserControl, IDataGridViewCustomCell
    {
        public event DataGridViewRowCustomEventHandler RowCustomEvent;

        public object DataSource
        {
            get; set;
        }
        public GridTable_CustomCell()
        {
            InitializeComponent();
        }



        private void ucBtnExt1_BtnClick(object sender, EventArgs e)
        {
            if (RowCustomEvent != null)
            {
                RowCustomEvent(DataSource, new DataGridViewRowCustomEventArgs() { EventName = "Modify" });
            }
        }


        public void SetBindSource(object obj, int index)
        {
            DataSource = obj;
            if (obj != null)
            {
                if (obj is Strategy mStrategy)
                {
                    switchActive.Checked = mStrategy.IsActive;
                }
            }
        }

        private void ucBtnExt2_Click(object sender, EventArgs e)
        {
            if (RowCustomEvent != null)
            {
                RowCustomEvent(DataSource, new DataGridViewRowCustomEventArgs() { EventName = "Delete" });
            }
            if (DataSource != null)
            {

            }
        }

        private void switchActive_CheckedChanged(object sender, EventArgs e)
        {
            if (DataSource != null && DataSource is Strategy strategy)
            {
                strategy.IsActive = switchActive.Checked;
            }
        }
    }
}
