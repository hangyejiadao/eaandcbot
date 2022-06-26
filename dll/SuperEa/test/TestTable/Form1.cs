using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

using Common.UserControls;

using HZH_Controls.Controls;

using NetMQ;
using NetMQ.Sockets;

using Test.UC;

namespace TestTable {
    public partial class Form1 : Form {
        public Form1() {
            this.Dock = DockStyle.Fill;
            InitializeComponent();
        }

        private void Form1_Load(object sender, EventArgs e) {
            var lstCulumns = new List<DataGridViewColumnEntity>();

            lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "ID", CustomCellType = typeof(UserValueLabel), HeadText = "编号", Width = 250, WidthType = SizeType.Absolute });
            lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "Name", CustomCellType = typeof(UserValueLabel), HeadText = "姓名", Width = 50, WidthType = SizeType.Percent });
            lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "Age", HeadText = "年龄", Width = 50, WidthType = SizeType.Percent });
            lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "Birthday", HeadText = "生日", Width = 50, WidthType = SizeType.Percent, Format = (a) => { return ((DateTime)a).ToString("yyyy-MM-dd"); } });
            lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "Sex", HeadText = "性别", Width = 50, WidthType = SizeType.Percent, Format = (a) => { return ((int)a) == 0 ? "女" : "男"; } });
            //lstCulumns.Add(new DataGridViewColumnEntity() { Width = 155, WidthType = SizeType.Absolute, CustomCellType = typeof(UCTestGridTable_CustomCell) });
            this.ucDataGridView2.Columns = lstCulumns;
            this.ucDataGridView2.IsShowCheckBox = true;
            List<object> lstSource = new List<object>();
            for (int i = 0; i < 50; i++) {
                TestModel model = new TestModel() {
                    ID = i.ToString(),
                    Age = 3 * i,
                    Name = "姓名——" + i,
                    Birthday = DateTime.Now.AddYears(-10),
                    Sex = i % 2
                };
                lstSource.Add(model);
            }
            this.ucDataGridView2.DataSource = lstSource;
        }

        private void ucDataGridView2_Load(object sender, EventArgs e) {

        }
    }


    
}
