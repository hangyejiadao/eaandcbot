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
            this.groupPanelExt1.SuspendLayout();
            this.groupPanelExt2.SuspendLayout();
            this.groupPanelExt3.SuspendLayout();
            this.SuspendLayout();
            // 
            // groupPanelExt1
            // 
            this.groupPanelExt1.Controls.Add(this.btnLine);
            this.groupPanelExt1.Controls.Add(this.btnMoveAverage);
            this.groupPanelExt1.Location = new System.Drawing.Point(47, 9);
            this.groupPanelExt1.Name = "groupPanelExt1";
            this.groupPanelExt1.Size = new System.Drawing.Size(457, 120);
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
            this.btnLine.Location = new System.Drawing.Point(159, 15);
            this.btnLine.Name = "btnLine";
            this.btnLine.Size = new System.Drawing.Size(100, 40);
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
            this.btnMoveAverage.Location = new System.Drawing.Point(19, 15);
            this.btnMoveAverage.Name = "btnMoveAverage";
            this.btnMoveAverage.Size = new System.Drawing.Size(100, 40);
            this.btnMoveAverage.TabIndex = 0;
            this.btnMoveAverage.Text = "均线";
            this.btnMoveAverage.Click += new System.EventHandler(this.btnMoveAverage_Click);
            // 
            // groupPanelExt2
            // 
            this.groupPanelExt2.Controls.Add(this.btnMacd);
            this.groupPanelExt2.Controls.Add(this.btnRsi);
            this.groupPanelExt2.Location = new System.Drawing.Point(47, 146);
            this.groupPanelExt2.Name = "groupPanelExt2";
            this.groupPanelExt2.Size = new System.Drawing.Size(457, 120);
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
            this.btnMacd.Location = new System.Drawing.Point(159, 13);
            this.btnMacd.Name = "btnMacd";
            this.btnMacd.Size = new System.Drawing.Size(100, 40);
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
            this.btnRsi.Location = new System.Drawing.Point(19, 13);
            this.btnRsi.Name = "btnRsi";
            this.btnRsi.Size = new System.Drawing.Size(100, 40);
            this.btnRsi.TabIndex = 0;
            this.btnRsi.Text = "Rsi";
            this.btnRsi.Click += new System.EventHandler(this.btnRsi_Click);
            // 
            // groupPanelExt3
            // 
            this.groupPanelExt3.Controls.Add(this.cbxTradeFrequency);
            this.groupPanelExt3.Controls.Add(this.label1);
            this.groupPanelExt3.Location = new System.Drawing.Point(47, 294);
            this.groupPanelExt3.Name = "groupPanelExt3";
            this.groupPanelExt3.Size = new System.Drawing.Size(598, 173);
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
            this.cbxTradeFrequency.Font = new System.Drawing.Font("微软雅黑", 12F);
            this.cbxTradeFrequency.IsRadius = true;
            this.cbxTradeFrequency.IsShowRect = true;
            this.cbxTradeFrequency.ItemWidth = 70;
            this.cbxTradeFrequency.Location = new System.Drawing.Point(142, 24);
            this.cbxTradeFrequency.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            this.cbxTradeFrequency.Name = "cbxTradeFrequency";
            this.cbxTradeFrequency.RectColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(192)))));
            this.cbxTradeFrequency.RectWidth = 1;
            this.cbxTradeFrequency.SelectedIndex = -1;
            this.cbxTradeFrequency.SelectedValue = "";
            this.cbxTradeFrequency.Size = new System.Drawing.Size(173, 32);
            this.cbxTradeFrequency.Source = null;
            this.cbxTradeFrequency.TabIndex = 1;
            this.cbxTradeFrequency.TextValue = null;
            this.cbxTradeFrequency.TriangleColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(59)))));
            this.cbxTradeFrequency.SelectedChangedEvent += new System.EventHandler(this.cbxTradeFrequency_SelectedChangedEvent);
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(66, 33);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(53, 12);
            this.label1.TabIndex = 0;
            this.label1.Text = "循环周期";
            // 
            // OpenOrderCondition
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(724, 517);
            this.Controls.Add(this.groupPanelExt3);
            this.Controls.Add(this.groupPanelExt2);
            this.Controls.Add(this.groupPanelExt1);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.Name = "OpenOrderCondition";
            this.Text = "开仓条件";
            this.Load += new System.EventHandler(this.OpenOrderCondition_Load);
            this.groupPanelExt1.ResumeLayout(false);
            this.groupPanelExt2.ResumeLayout(false);
            this.groupPanelExt3.ResumeLayout(false);
            this.groupPanelExt3.PerformLayout();
            this.ResumeLayout(false);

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
    }
}