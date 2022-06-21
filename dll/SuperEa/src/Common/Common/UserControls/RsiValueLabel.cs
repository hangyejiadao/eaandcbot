using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

using Common.Entities;

using HZH_Controls.Controls;

namespace Common.UserControls {
    public partial class RsiValueLabel : UserControl, IDataGridViewCustomCell {
        public RsiValueLabel() {
            InitializeComponent();
        }

        public object DataSource { get; set; }

        public event DataGridViewRowCustomEventHandler RowCustomEvent;

        public void SetBindSource(object obj, DataGridViewColumnEntity pams) {
            if (obj != null && obj is IndicatorStaticData data) {
                DataSource = obj;
                this.label1.Text = data.FourHourValue;
                 
            }
        }

        protected override void OnPaint(PaintEventArgs pe) {
            base.OnPaint(pe);
        }
    }
}
