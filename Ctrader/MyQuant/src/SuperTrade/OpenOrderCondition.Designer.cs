namespace SuperEa {
    partial class OpenOrderCondition {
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
            this.btnLine = new WinformControlLibraryExtension.ButtonExt();
            this.btnMoveAverage = new WinformControlLibraryExtension.ButtonExt();
            this.groupPanelExt2 = new WinformControlLibraryExtension.GroupPanelExt();
            this.btnMacd = new WinformControlLibraryExtension.ButtonExt();
            this.btnRsi = new WinformControlLibraryExtension.ButtonExt();
            this.groupPanelExt3 = new WinformControlLibraryExtension.GroupPanelExt();
            this.cbxTradeFrequency = new HZH_Controls.Controls.UCCombox();
            this.label1 = new System.Windows.Forms.Label();
            this.isOpenSell = new WinformControlLibraryExtension.SwitchButtonExt();
            this.isOpenBuy = new WinformControlLibraryExtension.SwitchButtonExt();
            this.lbl = new System.Windows.Forms.Label();
            this.label2 = new System.Windows.Forms.Label();
            this.buttonExt1 = new WinformControlLibraryExtension.ButtonExt();
            this.groupPanelExt1.SuspendLayout();
            this.groupPanelExt2.SuspendLayout();
            this.groupPanelExt3.SuspendLayout();
            this.SuspendLayout();
            // 
            // groupPanelExt1
            // 
            this.groupPanelExt1.Controls.Add(this.btnLine);
            this.groupPanelExt1.Controls.Add(this.btnMoveAverage);
            this.groupPanelExt1.Location = new System.Drawing.Point(55, 13);
            this.groupPanelExt1.Name = "groupPanelExt1";
            this.groupPanelExt1.Size = new System.Drawing.Size(533, 170);
            this.groupPanelExt1.TabIndex = 0;
            this.groupPanelExt1.TabStop = false;
            this.groupPanelExt1.Title = "趋势类";
            this.groupPanelExt1.TitleTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            // 
            // btnLine
            // 
            this.btnLine.Animation.Options.AllTransformTime = 250D;
            this.btnLine.Animation.Options.Data = null;
            this.btnLine.BackColor = System.Drawing.Color.Gray;
            this.btnLine.FlatAppearance.BorderSize = 0;
            this.btnLine.Location = new System.Drawing.Point(186, 21);
            this.btnLine.Margin = new System.Windows.Forms.Padding(4);
            this.btnLine.Name = "btnLine";
            this.btnLine.Size = new System.Drawing.Size(117, 57);
            this.btnLine.TabIndex = 1;
            this.btnLine.Text = "画线面板";
            this.btnLine.Click += new System.EventHandler(this.btnLine_Click);
            // 
            // btnMoveAverage
            // 
            this.btnMoveAverage.Animation.Options.AllTransformTime = 250D;
            this.btnMoveAverage.Animation.Options.Data = null;
            this.btnMoveAverage.BackColor = System.Drawing.Color.Gray;
            this.btnMoveAverage.FlatAppearance.BorderSize = 0;
            this.btnMoveAverage.Location = new System.Drawing.Point(22, 21);
            this.btnMoveAverage.Margin = new System.Windows.Forms.Padding(4);
            this.btnMoveAverage.Name = "btnMoveAverage";
            this.btnMoveAverage.Size = new System.Drawing.Size(117, 57);
            this.btnMoveAverage.TabIndex = 0;
            this.btnMoveAverage.Text = "均线";
            this.btnMoveAverage.Click += new System.EventHandler(this.btnMoveAverage_Click);
            // 
            // groupPanelExt2
            // 
            this.groupPanelExt2.Controls.Add(this.btnMacd);
            this.groupPanelExt2.Controls.Add(this.btnRsi);
            this.groupPanelExt2.Location = new System.Drawing.Point(55, 207);
            this.groupPanelExt2.Name = "groupPanelExt2";
            this.groupPanelExt2.Size = new System.Drawing.Size(533, 170);
            this.groupPanelExt2.TabIndex = 0;
            this.groupPanelExt2.TabStop = false;
            this.groupPanelExt2.Title = "震荡类";
            this.groupPanelExt2.TitleTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.groupPanelExt2.Click += new System.EventHandler(this.groupPanelExt2_Click);
            // 
            // btnMacd
            // 
            this.btnMacd.Animation.Options.AllTransformTime = 250D;
            this.btnMacd.Animation.Options.Data = null;
            this.btnMacd.BackColor = System.Drawing.Color.Gray;
            this.btnMacd.FlatAppearance.BorderSize = 0;
            this.btnMacd.Location = new System.Drawing.Point(186, 18);
            this.btnMacd.Margin = new System.Windows.Forms.Padding(4);
            this.btnMacd.Name = "btnMacd";
            this.btnMacd.Size = new System.Drawing.Size(117, 57);
            this.btnMacd.TabIndex = 1;
            this.btnMacd.Text = "Macd";
            this.btnMacd.Click += new System.EventHandler(this.buttonExt1_Click);
            // 
            // btnRsi
            // 
            this.btnRsi.Animation.Options.AllTransformTime = 250D;
            this.btnRsi.Animation.Options.Data = null;
            this.btnRsi.BackColor = System.Drawing.Color.Gray;
            this.btnRsi.FlatAppearance.BorderSize = 0;
            this.btnRsi.Location = new System.Drawing.Point(22, 18);
            this.btnRsi.Margin = new System.Windows.Forms.Padding(4);
            this.btnRsi.Name = "btnRsi";
            this.btnRsi.Size = new System.Drawing.Size(117, 57);
            this.btnRsi.TabIndex = 0;
            this.btnRsi.Text = "Rsi";
            this.btnRsi.Click += new System.EventHandler(this.btnRsi_Click);
            // 
            // groupPanelExt3
            // 
            this.groupPanelExt3.Controls.Add(this.cbxTradeFrequency);
            this.groupPanelExt3.Controls.Add(this.label1);
            this.groupPanelExt3.Location = new System.Drawing.Point(55, 416);
            this.groupPanelExt3.Name = "groupPanelExt3";
            this.groupPanelExt3.Size = new System.Drawing.Size(698, 245);
            this.groupPanelExt3.TabIndex = 0;
            this.groupPanelExt3.TabStop = false;
            this.groupPanelExt3.Title = "震荡类";
            this.groupPanelExt3.TitleTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.groupPanelExt3.Click += new System.EventHandler(this.groupPanelExt3_Click);
            // 
            // cbxTradeFrequency
            // 
            this.cbxTradeFrequency.BackColor = System.Drawing.Color.OrangeRed;
            this.cbxTradeFrequency.BackColorExt = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(192)))));
            this.cbxTradeFrequency.BoxStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cbxTradeFrequency.ConerRadius = 5;
            this.cbxTradeFrequency.DropPanelHeight = -1;
            this.cbxTradeFrequency.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(192)))));
            this.cbxTradeFrequency.Font = new System.Drawing.Font("微软雅黑", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.cbxTradeFrequency.IsRadius = true;
            this.cbxTradeFrequency.IsShowRect = true;
            this.cbxTradeFrequency.ItemWidth = 70;
            this.cbxTradeFrequency.Location = new System.Drawing.Point(166, 34);
            this.cbxTradeFrequency.Margin = new System.Windows.Forms.Padding(5, 7, 5, 7);
            this.cbxTradeFrequency.Name = "cbxTradeFrequency";
            this.cbxTradeFrequency.RectColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(192)))));
            this.cbxTradeFrequency.RectWidth = 1;
            this.cbxTradeFrequency.SelectedIndex = -1;
            this.cbxTradeFrequency.SelectedValue = "";
            this.cbxTradeFrequency.Size = new System.Drawing.Size(202, 45);
            this.cbxTradeFrequency.Source = null;
            this.cbxTradeFrequency.TabIndex = 1;
            this.cbxTradeFrequency.TextValue = null;
            this.cbxTradeFrequency.TriangleColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(59)))));
            this.cbxTradeFrequency.SelectedChangedEvent += new System.EventHandler(this.cbxTradeFrequency_SelectedChangedEvent);
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(77, 47);
            this.label1.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(56, 17);
            this.label1.TabIndex = 0;
            this.label1.Text = "循环周期";
            // 
            // isOpenSell
            // 
            this.isOpenSell.BackColor = System.Drawing.Color.Transparent;
            this.isOpenSell.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
            this.isOpenSell.CausesValidation = false;
            this.isOpenSell.CheckedBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
            this.isOpenSell.CheckedSlideBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.isOpenSell.DisableBorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(192)))), ((int)(((byte)(192)))));
            this.isOpenSell.DisableSlideBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.isOpenSell.DisableSlideBorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.isOpenSell.DisableTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(128)))), ((int)(((byte)(128)))), ((int)(((byte)(128)))));
            this.isOpenSell.Font = new System.Drawing.Font("宋体", 11F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.isOpenSell.Location = new System.Drawing.Point(890, 154);
            this.isOpenSell.Margin = new System.Windows.Forms.Padding(4);
            this.isOpenSell.Name = "isOpenSell";
            this.isOpenSell.Size = new System.Drawing.Size(109, 41);
            this.isOpenSell.Style = WinformControlLibraryExtension.SwitchButtonExt.SwitchSlideStyles.Excircle;
            this.isOpenSell.TabIndex = 32;
            this.isOpenSell.Text = "switchButtonExt2";
            this.isOpenSell.UnCheckedBorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(191)))), ((int)(((byte)(220)))), ((int)(((byte)(189)))));
            this.isOpenSell.UnCheckedSlideBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.isOpenSell.UnCheckedSlideBorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.isOpenSell.UnCheckedTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            // 
            // isOpenBuy
            // 
            this.isOpenBuy.BackColor = System.Drawing.Color.Transparent;
            this.isOpenBuy.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
            this.isOpenBuy.CausesValidation = false;
            this.isOpenBuy.CheckedBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
            this.isOpenBuy.CheckedSlideBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.isOpenBuy.DisableBorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(192)))), ((int)(((byte)(192)))));
            this.isOpenBuy.DisableSlideBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.isOpenBuy.DisableSlideBorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.isOpenBuy.DisableTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(128)))), ((int)(((byte)(128)))), ((int)(((byte)(128)))));
            this.isOpenBuy.Font = new System.Drawing.Font("宋体", 11F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.isOpenBuy.Location = new System.Drawing.Point(894, 60);
            this.isOpenBuy.Margin = new System.Windows.Forms.Padding(4);
            this.isOpenBuy.Name = "isOpenBuy";
            this.isOpenBuy.Size = new System.Drawing.Size(105, 41);
            this.isOpenBuy.Style = WinformControlLibraryExtension.SwitchButtonExt.SwitchSlideStyles.Excircle;
            this.isOpenBuy.TabIndex = 31;
            this.isOpenBuy.Text = "switchExt3";
            this.isOpenBuy.UnCheckedBorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(191)))), ((int)(((byte)(220)))), ((int)(((byte)(189)))));
            this.isOpenBuy.UnCheckedSlideBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.isOpenBuy.UnCheckedSlideBorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.isOpenBuy.UnCheckedTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            // 
            // lbl
            // 
            this.lbl.AutoSize = true;
            this.lbl.Location = new System.Drawing.Point(720, 162);
            this.lbl.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.lbl.Name = "lbl";
            this.lbl.Size = new System.Drawing.Size(56, 17);
            this.lbl.TabIndex = 30;
            this.lbl.Text = "空单开仓";
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(720, 70);
            this.label2.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(56, 17);
            this.label2.TabIndex = 29;
            this.label2.Text = "多单开仓";
            // 
            // buttonExt1
            // 
            this.buttonExt1.Animation.Options.AllTransformTime = 250D;
            this.buttonExt1.Animation.Options.Data = null;
            this.buttonExt1.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt1.FlatAppearance.BorderSize = 0;
            this.buttonExt1.Location = new System.Drawing.Point(890, 554);
            this.buttonExt1.Name = "buttonExt1";
            this.buttonExt1.Size = new System.Drawing.Size(100, 40);
            this.buttonExt1.TabIndex = 33;
            this.buttonExt1.Text = "保存";
            this.buttonExt1.UseVisualStyleBackColor = true;
            this.buttonExt1.Click += new System.EventHandler(this.buttonExt1_Click_1);
            // 
            // OpenOrderCondition
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1221, 732);
            this.Controls.Add(this.buttonExt1);
            this.Controls.Add(this.isOpenSell);
            this.Controls.Add(this.isOpenBuy);
            this.Controls.Add(this.lbl);
            this.Controls.Add(this.label2);
            this.Controls.Add(this.groupPanelExt3);
            this.Controls.Add(this.groupPanelExt2);
            this.Controls.Add(this.groupPanelExt1);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.Margin = new System.Windows.Forms.Padding(4);
            this.MaximizeBox = false;
            this.Name = "OpenOrderCondition";
            this.Text = "开仓条件";
            this.Load += new System.EventHandler(this.OpenOrderCondition_Load);
            this.groupPanelExt1.ResumeLayout(false);
            this.groupPanelExt2.ResumeLayout(false);
            this.groupPanelExt3.ResumeLayout(false);
            this.groupPanelExt3.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt1;
        private WinformControlLibraryExtension.ButtonExt btnMoveAverage;
        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt2;
        private WinformControlLibraryExtension.ButtonExt btnRsi;
        private WinformControlLibraryExtension.ButtonExt btnMacd;
        private WinformControlLibraryExtension.ButtonExt btnLine;
        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt3;
        private System.Windows.Forms.Label label1;
        private HZH_Controls.Controls.UCCombox cbxTradeFrequency;
        private WinformControlLibraryExtension.SwitchButtonExt isOpenSell;
        private WinformControlLibraryExtension.SwitchButtonExt isOpenBuy;
        private System.Windows.Forms.Label lbl;
        private System.Windows.Forms.Label label2;
        private WinformControlLibraryExtension.ButtonExt buttonExt1;
    }
}