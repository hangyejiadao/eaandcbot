using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Common.UserControls {
    public partial class UserLabel : UserControl {
        public UserLabel() {
            InitializeComponent();
        }


        public string LabelText { get; set; }


        protected override void OnPaint(PaintEventArgs e) {
            this.label1.Text = LabelText;
            base.OnPaint(e);
        }
    }
}
