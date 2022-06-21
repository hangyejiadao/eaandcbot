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

using NetMQ;
using NetMQ.Sockets;

namespace TestTable {
    public partial class Form1 : Form {
        public Form1() {
            InitializeComponent();
        }

        private void Form1_Load(object sender, EventArgs e) {
            //using (var client = new RequestSocket("tcp://127.0.0.1:1080")) {
            //    client.SendFrame("asdfadf");
            //    var res = client.ReceiveFrameString();
            //}
            this.ucDataGridView1.RowType = typeof(UCDataGridViewTreeRow);
            List<DataGridViewColumnEntity> lstCulumns = new List<DataGridViewColumnEntity>();
            lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "ID", HeadText = "编号", Width = 100,  WidthType = SizeType.Absolute });
            lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "Name", HeadText = "姓名", Width = 150, WidthType = SizeType.Absolute });
            lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "Age", HeadText = "年龄", Width = 150, WidthType = SizeType.Absolute });
            lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "Birthday", HeadText = "生日", Width = 150, WidthType = SizeType.Absolute, Format = (a) => { return ((DateTime)a).ToString("yyyy-MM-dd"); } });
            lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "Sex", HeadText = "性别", Width = 150, WidthType = SizeType.Absolute, Format = (a) => { return ((int)a) == 0 ? "女" : "男"; } });
            this.ucDataGridView1.Columns = lstCulumns;
            this.ucDataGridView1.IsShowCheckBox = true;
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
                // AddChilds(model, 5);
            }

            this.ucDataGridView1.DataSource = lstSource;
        }

        private void AddChilds(TestModel tm, int intCount) {
            if (intCount <= 0)
                return;
            tm.Childrens = new List<TestModel>();
            for (int i = 0; i < 5; i++) {
                TestModel model = new TestModel() {
                    ID = i.ToString(),
                    Age = 3 * i,
                    Name = "姓名——" + i,
                    Birthday = DateTime.Now.AddYears(-10),
                    Sex = i % 2
                };
                tm.Childrens.Add(model);
                AddChilds(model, intCount - 1);
            }
        }


        public class Style : UserControl, IDataGridViewCustomCell {
            public object DataSource { get; set; }

            public event DataGridViewRowCustomEventHandler RowCustomEvent;

            public Style() {
                this.SuspendLayout();
                // 
                // UCTestGridTable_CustomCellIcon
                // 
                //this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
                //this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
                //this.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Center;
                
                //this.Name = "UCTestGridTable_CustomCellIcon";
                //this.Size = new System.Drawing.Size(28, 28);
                this.ResumeLayout(false);
                //ucBtnExt1.BtnClick += new System.EventHandler(this.ucBtnExt1_BtnClick);
            }

            public void SetBindSource(object obj) {
                if (obj != null) {
                    DataSource = obj;
                     this.BackColor = Color.Green;
                    //this.ForeColor = Color.Hi;
                    
                }
            }
        }
    }
}
