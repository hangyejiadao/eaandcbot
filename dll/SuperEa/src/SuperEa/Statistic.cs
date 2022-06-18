using System;
using System.Collections.Generic;
using System.Windows.Forms;

using Common;

using HZH_Controls.Controls;

using Newtonsoft.Json;

namespace SuperEa {
    public partial class Statistic : Form {
        public Statistic() {
            InitializeComponent();
        }

        private void Statistic_Load(object sender, System.EventArgs e) {
            MaximizeBox = false;
            DrawIndicatorData();
        }


        private async void DrawIndicatorData() {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.GetIndicatorData(), (e) => {
                MessageBox.Show(JsonConvert.SerializeObject(e));
                this.ucDataGridView1.RowType = typeof(UCDataGridViewTreeRow);
                List<DataGridViewColumnEntity> lstCulumns = new List<DataGridViewColumnEntity>();
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "ID", HeadText = "编号", Width = 100, WidthType = SizeType.Absolute });
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "Name", HeadText = "姓名", Width = 150, WidthType = SizeType.Absolute });
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "Age", HeadText = "年龄", Width = 150, WidthType = SizeType.Absolute });
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "Birthday", HeadText = "生日", Width = 150, WidthType = SizeType.Absolute, Format = (a) => { return ((DateTime)a).ToString("yyyy-MM-dd"); } });
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "Sex", HeadText = "性别", Width = 150, WidthType = SizeType.Absolute, Format = (a) => { return ((int)a) == 0 ? "女" : "男"; } });
                this.ucDataGridView1.Columns = lstCulumns;
                this.ucDataGridView1.IsShowCheckBox = true;
                List<object> lstSource = new List<object>();
                for (int i = 0; i < 50; i++) {

                    // AddChilds(model, 5);
                }

                this.ucDataGridView1.DataSource = lstSource;
            });
        }



    }
}
