namespace SuperEa {
    partial class OpenOrderDialog {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing) {
            if (disposing && (components != null)) {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent() {
            this.groupPanelExt1 = new WinformControlLibraryExtension.GroupPanelExt();
            this.txtGuaStartPrice = new System.Windows.Forms.TextBox();
            this.label5 = new System.Windows.Forms.Label();
            this.txtGuaSell = new WinformControlLibraryExtension.ButtonExt();
            this.btnGuaBuy = new WinformControlLibraryExtension.ButtonExt();
            this.btnSell = new HZH_Controls.Controls.UCBtnExt();
            this.btnBuy = new HZH_Controls.Controls.UCBtnExt();
            this.buttonExt4 = new WinformControlLibraryExtension.ButtonExt();
            this.buttonExt3 = new WinformControlLibraryExtension.ButtonExt();
            this.buttonExt2 = new WinformControlLibraryExtension.ButtonExt();
            this.txtHangqing = new System.Windows.Forms.TextBox();
            this.txtYinkuibi = new System.Windows.Forms.TextBox();
            this.label1 = new System.Windows.Forms.Label();
            this.label2 = new System.Windows.Forms.Label();
            this.openFileDialog1 = new System.Windows.Forms.OpenFileDialog();
            this.groupPanelExt1.SuspendLayout();
            this.SuspendLayout();
            // 
            // groupPanelExt1
            // 
            this.groupPanelExt1.Controls.Add(this.txtGuaStartPrice);
            this.groupPanelExt1.Controls.Add(this.label5);
            this.groupPanelExt1.Controls.Add(this.txtGuaSell);
            this.groupPanelExt1.Controls.Add(this.btnGuaBuy);
            this.groupPanelExt1.Location = new System.Drawing.Point(30, 73);
            this.groupPanelExt1.Name = "groupPanelExt1";
            this.groupPanelExt1.Size = new System.Drawing.Size(423, 150);
            this.groupPanelExt1.TabIndex = 0;
            this.groupPanelExt1.TabStop = false;
            this.groupPanelExt1.Title = "挂单";
            this.groupPanelExt1.TitleTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.groupPanelExt1.Click += new System.EventHandler(this.groupPanelExt1_Click);
            // 
            // txtGuaStartPrice
            // 
            this.txtGuaStartPrice.Location = new System.Drawing.Point(147, 12);
            this.txtGuaStartPrice.Name = "txtGuaStartPrice";
            this.txtGuaStartPrice.Size = new System.Drawing.Size(131, 21);
            this.txtGuaStartPrice.TabIndex = 6;
            // 
            // label5
            // 
            this.label5.Font = new System.Drawing.Font("宋体", 18F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.label5.Location = new System.Drawing.Point(32, 12);
            this.label5.Name = "label5";
            this.label5.Size = new System.Drawing.Size(119, 32);
            this.label5.TabIndex = 2;
            this.label5.Text = "开始价格";
            // 
            // txtGuaSell
            // 
            this.txtGuaSell.Animation.Options.AllTransformTime = 250D;
            this.txtGuaSell.Animation.Options.Data = null;
            this.txtGuaSell.BackColor = System.Drawing.Color.OliveDrab;
            this.txtGuaSell.FlatAppearance.BorderSize = 0;
            this.txtGuaSell.Location = new System.Drawing.Point(229, 60);
            this.txtGuaSell.Name = "txtGuaSell";
            this.txtGuaSell.Size = new System.Drawing.Size(100, 40);
            this.txtGuaSell.TabIndex = 1;
            this.txtGuaSell.Text = "挂空单";
            this.txtGuaSell.UseVisualStyleBackColor = true;
            this.txtGuaSell.Click += new System.EventHandler(this.txtGuaSell_Click);
            // 
            // btnGuaBuy
            // 
            this.btnGuaBuy.Animation.Options.AllTransformTime = 250D;
            this.btnGuaBuy.Animation.Options.Data = null;
            this.btnGuaBuy.BackColor = System.Drawing.Color.OliveDrab;
            this.btnGuaBuy.FlatAppearance.BorderSize = 0;
            this.btnGuaBuy.Location = new System.Drawing.Point(36, 60);
            this.btnGuaBuy.Name = "btnGuaBuy";
            this.btnGuaBuy.Size = new System.Drawing.Size(100, 40);
            this.btnGuaBuy.TabIndex = 0;
            this.btnGuaBuy.Text = "挂多单";
            this.btnGuaBuy.UseVisualStyleBackColor = true;
            this.btnGuaBuy.Click += new System.EventHandler(this.btnGuaBuy_Click);
            // 
            // btnSell
            // 
            this.btnSell.BackColor = System.Drawing.Color.White;
            this.btnSell.BtnBackColor = System.Drawing.Color.White;
            this.btnSell.BtnFont = new System.Drawing.Font("微软雅黑", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.btnSell.BtnForeColor = System.Drawing.Color.White;
            this.btnSell.BtnText = "Sell";
            this.btnSell.ConerRadius = 5;
            this.btnSell.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnSell.EnabledMouseEffect = false;
            this.btnSell.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(59)))));
            this.btnSell.Font = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.btnSell.IsRadius = true;
            this.btnSell.IsShowRect = true;
            this.btnSell.IsShowTips = false;
            this.btnSell.Location = new System.Drawing.Point(454, 583);
            this.btnSell.Margin = new System.Windows.Forms.Padding(0);
            this.btnSell.Name = "btnSell";
            this.btnSell.RectColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(58)))));
            this.btnSell.RectWidth = 1;
            this.btnSell.Size = new System.Drawing.Size(154, 38);
            this.btnSell.TabIndex = 58;
            this.btnSell.TabStop = false;
            this.btnSell.TipsColor = System.Drawing.Color.FromArgb(((int)(((byte)(232)))), ((int)(((byte)(30)))), ((int)(((byte)(99)))));
            this.btnSell.TipsText = "";
            this.btnSell.BtnClick += new System.EventHandler(this.btnSell_BtnClickAsync);
            // 
            // btnBuy
            // 
            this.btnBuy.BackColor = System.Drawing.Color.White;
            this.btnBuy.BtnBackColor = System.Drawing.Color.White;
            this.btnBuy.BtnFont = new System.Drawing.Font("微软雅黑", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.btnBuy.BtnForeColor = System.Drawing.Color.White;
            this.btnBuy.BtnText = "Buy";
            this.btnBuy.ConerRadius = 5;
            this.btnBuy.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnBuy.EnabledMouseEffect = false;
            this.btnBuy.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(59)))));
            this.btnBuy.Font = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.btnBuy.IsRadius = true;
            this.btnBuy.IsShowRect = true;
            this.btnBuy.IsShowTips = false;
            this.btnBuy.Location = new System.Drawing.Point(30, 583);
            this.btnBuy.Margin = new System.Windows.Forms.Padding(0);
            this.btnBuy.Name = "btnBuy";
            this.btnBuy.RectColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(58)))));
            this.btnBuy.RectWidth = 1;
            this.btnBuy.Size = new System.Drawing.Size(154, 38);
            this.btnBuy.TabIndex = 57;
            this.btnBuy.TabStop = false;
            this.btnBuy.TipsColor = System.Drawing.Color.FromArgb(((int)(((byte)(232)))), ((int)(((byte)(30)))), ((int)(((byte)(99)))));
            this.btnBuy.TipsText = "";
            this.btnBuy.BtnClick += new System.EventHandler(this.btnBuy_BtnClick);
            // 
            // buttonExt4
            // 
            this.buttonExt4.Animation.Options.AllTransformTime = 250D;
            this.buttonExt4.Animation.Options.Data = null;
            this.buttonExt4.Animation.ZoomValue = 4;
            this.buttonExt4.BackColor = System.Drawing.Color.LightCoral;
            this.buttonExt4.FlatAppearance.BorderSize = 0;
            this.buttonExt4.Location = new System.Drawing.Point(353, 22);
            this.buttonExt4.Name = "buttonExt4";
            this.buttonExt4.Size = new System.Drawing.Size(100, 32);
            this.buttonExt4.TabIndex = 56;
            this.buttonExt4.Text = "一键平仓";
            this.buttonExt4.Click += new System.EventHandler(this.buttonExt4_Click);
            // 
            // buttonExt3
            // 
            this.buttonExt3.Animation.Options.AllTransformTime = 250D;
            this.buttonExt3.Animation.Options.Data = null;
            this.buttonExt3.Animation.ZoomValue = 4;
            this.buttonExt3.BackColor = System.Drawing.Color.LightCoral;
            this.buttonExt3.FlatAppearance.BorderSize = 0;
            this.buttonExt3.Location = new System.Drawing.Point(179, 22);
            this.buttonExt3.Name = "buttonExt3";
            this.buttonExt3.Size = new System.Drawing.Size(100, 32);
            this.buttonExt3.TabIndex = 55;
            this.buttonExt3.Text = "全平空单";
            this.buttonExt3.Click += new System.EventHandler(this.buttonExt3_Click);
            // 
            // buttonExt2
            // 
            this.buttonExt2.Animation.Options.AllTransformTime = 250D;
            this.buttonExt2.Animation.Options.Data = null;
            this.buttonExt2.Animation.ZoomValue = 4;
            this.buttonExt2.BackColor = System.Drawing.Color.LightCoral;
            this.buttonExt2.FlatAppearance.BorderSize = 0;
            this.buttonExt2.Location = new System.Drawing.Point(30, 22);
            this.buttonExt2.Name = "buttonExt2";
            this.buttonExt2.Size = new System.Drawing.Size(100, 32);
            this.buttonExt2.TabIndex = 54;
            this.buttonExt2.Text = "全平多单";
            this.buttonExt2.Click += new System.EventHandler(this.buttonExt2_Click);
            // 
            // txtHangqing
            // 
            this.txtHangqing.Location = new System.Drawing.Point(204, 226);
            this.txtHangqing.Multiline = true;
            this.txtHangqing.Name = "txtHangqing";
            this.txtHangqing.Size = new System.Drawing.Size(404, 144);
            this.txtHangqing.TabIndex = 14;
            // 
            // txtYinkuibi
            // 
            this.txtYinkuibi.Location = new System.Drawing.Point(204, 393);
            this.txtYinkuibi.Multiline = true;
            this.txtYinkuibi.Name = "txtYinkuibi";
            this.txtYinkuibi.Size = new System.Drawing.Size(404, 93);
            this.txtYinkuibi.TabIndex = 14;
            // 
            // label1
            // 
            this.label1.Font = new System.Drawing.Font("宋体", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.label1.Location = new System.Drawing.Point(57, 248);
            this.label1.Margin = new System.Windows.Forms.Padding(2, 0, 2, 0);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(73, 25);
            this.label1.TabIndex = 59;
            this.label1.Text = "行情分析";
            // 
            // label2
            // 
            this.label2.Font = new System.Drawing.Font("宋体", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.label2.Location = new System.Drawing.Point(65, 437);
            this.label2.Margin = new System.Windows.Forms.Padding(2, 0, 2, 0);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(73, 25);
            this.label2.TabIndex = 60;
            this.label2.Text = "盈亏比分析";
            // 
            // openFileDialog1
            // 
            this.openFileDialog1.FileName = "openFileDialog1";
            // 
            // OpenOrderDialog
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(927, 642);
            this.Controls.Add(this.label2);
            this.Controls.Add(this.label1);
            this.Controls.Add(this.txtYinkuibi);
            this.Controls.Add(this.txtHangqing);
            this.Controls.Add(this.btnSell);
            this.Controls.Add(this.btnBuy);
            this.Controls.Add(this.buttonExt4);
            this.Controls.Add(this.buttonExt3);
            this.Controls.Add(this.buttonExt2);
            this.Controls.Add(this.groupPanelExt1);
            this.Name = "OpenOrderDialog";
            this.Text = "下单面板";
            this.Load += new System.EventHandler(this.OpenOrderDialog_Load);
            this.groupPanelExt1.ResumeLayout(false);
            this.groupPanelExt1.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt1;
        private System.Windows.Forms.TextBox txtGuaStartPrice;
        private System.Windows.Forms.Label label5;
        private WinformControlLibraryExtension.ButtonExt txtGuaSell;
        private WinformControlLibraryExtension.ButtonExt btnGuaBuy;
        private HZH_Controls.Controls.UCBtnExt btnSell;
        private HZH_Controls.Controls.UCBtnExt btnBuy;
        private WinformControlLibraryExtension.ButtonExt buttonExt4;
        private WinformControlLibraryExtension.ButtonExt buttonExt3;
        private WinformControlLibraryExtension.ButtonExt buttonExt2;
        private System.Windows.Forms.TextBox txtHangqing;
        private System.Windows.Forms.TextBox txtYinkuibi;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.OpenFileDialog openFileDialog1;
    }
}