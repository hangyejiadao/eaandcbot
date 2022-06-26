namespace TestTable {
    partial class Form1 {
        /// <summary>
        /// 必需的设计器变量。
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing) {
            if (disposing && (components != null)) {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows 窗体设计器生成的代码

        /// <summary>
        /// 设计器支持所需的方法 - 不要修改
        /// 使用代码编辑器修改此方法的内容。
        /// </summary>
        private void InitializeComponent() {
            this.ucDataGridView2 = new HZH_Controls.Controls.UCDataGridView();
            this.SuspendLayout();
            // 
            // ucDataGridView2
            // 
            this.ucDataGridView2.BackColor = System.Drawing.Color.White;
            this.ucDataGridView2.Columns = null;
            this.ucDataGridView2.DataSource = null;
            this.ucDataGridView2.HeadFont = new System.Drawing.Font("微软雅黑", 12F);
            this.ucDataGridView2.HeadHeight = 40;
            this.ucDataGridView2.HeadPadingLeft = 0;
            this.ucDataGridView2.HeadTextColor = System.Drawing.Color.Black;
            this.ucDataGridView2.IsShowCheckBox = false;
            this.ucDataGridView2.IsShowHead = true;
            this.ucDataGridView2.Location = new System.Drawing.Point(27, 29);
            this.ucDataGridView2.Name = "ucDataGridView2";
            this.ucDataGridView2.Padding = new System.Windows.Forms.Padding(0, 40, 0, 0);
            this.ucDataGridView2.RowHeight = 40;
            this.ucDataGridView2.RowType = typeof(HZH_Controls.Controls.UCDataGridViewRow);
            this.ucDataGridView2.Size = new System.Drawing.Size(1291, 582);
            this.ucDataGridView2.TabIndex = 0;
            this.ucDataGridView2.Load += new System.EventHandler(this.ucDataGridView2_Load);
            // 
            // Form1
            // 
            this.ClientSize = new System.Drawing.Size(1515, 675);
            this.Controls.Add(this.ucDataGridView2);
            this.Name = "Form1";
            this.Load += new System.EventHandler(this.Form1_Load);
            this.ResumeLayout(false);

        }

        #endregion

        private HZH_Controls.Controls.UCDataGridView ucDataGridView1;
        private HZH_Controls.Controls.UCDataGridView ucDataGridView2;
    }
}

