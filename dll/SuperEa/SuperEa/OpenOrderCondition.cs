using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

using Common.Share.Model;

using SuperEa.Model;

namespace SuperEa {
    public partial class OpenOrderCondition : Form {
        public OpenOrderCondition() {
            InitializeComponent();

            Init();
        }

        private void Init() {
            var executeTypeDatas = new List<ComboxModel<ExecuteFrequence>>() {
                new ComboxModel<ExecuteFrequence> { Value= ExecuteFrequence.Once,Text="一次性" },
                new ComboxModel<ExecuteFrequence> {Value=ExecuteFrequence.Circulation,Text="循环" },
            };
            executeFrequency.DisplayMember = "Text";
            executeFrequency.ValueMember = "Value";
            executeFrequency.DataSource = executeTypeDatas;
            executeFrequency.DropDownStyle = Sunny.UI.UIDropDownStyle.DropDownList;
        }

        private void uiButton2_Click(object sender, EventArgs e) {
            DrawLineDialog drawLineDialog = new DrawLineDialog();
            drawLineDialog.ShowDialog();
        }

        private void uiButton1_Click(object sender, EventArgs e) {

        }
    }
}
