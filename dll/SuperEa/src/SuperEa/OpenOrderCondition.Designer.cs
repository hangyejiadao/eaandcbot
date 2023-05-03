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
            this.buttonExt1 = new WinformControlLibraryExtension.ButtonExt();
            this.txtStrategyName = new HZH_Controls.Controls.TextBoxEx();
            this.label3 = new System.Windows.Forms.Label();
            this.ucRadioButton1 = new HZH_Controls.Controls.UCRadioButton();
            this.ucRadioButton2 = new HZH_Controls.Controls.UCRadioButton();
            this.groupPanelExt4 = new WinformControlLibraryExtension.GroupPanelExt();
            this.switchActive = new WinformControlLibraryExtension.SwitchButtonExt();
            this.sbCloseNotSame = new WinformControlLibraryExtension.SwitchButtonExt();
            this.txtProfit = new System.Windows.Forms.Label();
            this.label2 = new System.Windows.Forms.Label();
            this.groupPanelExt1.SuspendLayout();
            this.groupPanelExt2.SuspendLayout();
            this.groupPanelExt3.SuspendLayout();
            this.groupPanelExt4.SuspendLayout();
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
            this.groupPanelExt3.Controls.Add(this.label2);
            this.groupPanelExt3.Controls.Add(this.txtProfit);
            this.groupPanelExt3.Controls.Add(this.sbCloseNotSame);
            this.groupPanelExt3.Controls.Add(this.cbxTradeFrequency);
            this.groupPanelExt3.Location = new System.Drawing.Point(47, 294);
            this.groupPanelExt3.Name = "groupPanelExt3";
            this.groupPanelExt3.Size = new System.Drawing.Size(598, 173);
            this.groupPanelExt3.TabIndex = 0;
            this.groupPanelExt3.TabStop = false;
            this.groupPanelExt3.Title = "其他设置";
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
            this.cbxTradeFrequency.Location = new System.Drawing.Point(263, 33);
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
            // buttonExt1
            // 
            this.buttonExt1.Animation.Options.AllTransformTime = 250D;
            this.buttonExt1.Animation.Options.Data = null;
            this.buttonExt1.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt1.FlatAppearance.BorderSize = 0;
            this.buttonExt1.Location = new System.Drawing.Point(698, 427);
            this.buttonExt1.Name = "buttonExt1";
            this.buttonExt1.Size = new System.Drawing.Size(100, 40);
            this.buttonExt1.TabIndex = 33;
            this.buttonExt1.Text = "保存";
            this.buttonExt1.UseVisualStyleBackColor = true;
            this.buttonExt1.Click += new System.EventHandler(this.buttonExt1_Click_1);
            // 
            // txtStrategyName
            // 
            this.txtStrategyName.DecLength = 2;
            this.txtStrategyName.InputType = HZH_Controls.TextInputType.NotControl;
            this.txtStrategyName.Location = new System.Drawing.Point(698, 157);
            this.txtStrategyName.MaxValue = new decimal(new int[] {
            1000000,
            0,
            0,
            0});
            this.txtStrategyName.MinValue = new decimal(new int[] {
            1000000,
            0,
            0,
            -2147483648});
            this.txtStrategyName.MyRectangle = new System.Drawing.Rectangle(0, 0, 0, 0);
            this.txtStrategyName.Name = "txtStrategyName";
            this.txtStrategyName.OldText = null;
            this.txtStrategyName.PromptColor = System.Drawing.Color.Gray;
            this.txtStrategyName.PromptFont = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.txtStrategyName.PromptText = "";
            this.txtStrategyName.RegexPattern = "";
            this.txtStrategyName.Size = new System.Drawing.Size(175, 21);
            this.txtStrategyName.TabIndex = 57;
            // 
            // label3
            // 
            this.label3.Font = new System.Drawing.Font("宋体", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.label3.Location = new System.Drawing.Point(553, 157);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(113, 25);
            this.label3.TabIndex = 58;
            this.label3.Text = "策略名字";
            // 
            // ucRadioButton1
            // 
            this.ucRadioButton1.Checked = false;
            this.ucRadioButton1.GroupName = null;
            this.ucRadioButton1.Location = new System.Drawing.Point(19, 15);
            this.ucRadioButton1.Name = "ucRadioButton1";
            this.ucRadioButton1.Size = new System.Drawing.Size(132, 43);
            this.ucRadioButton1.TabIndex = 59;
            this.ucRadioButton1.Tag = "OrderType";
            this.ucRadioButton1.TextValue = "多单";
            this.ucRadioButton1.CheckedChangeEvent += new System.EventHandler(this.ucRadioButton1_CheckedChangeEvent);
            // 
            // ucRadioButton2
            // 
            this.ucRadioButton2.Checked = false;
            this.ucRadioButton2.GroupName = null;
            this.ucRadioButton2.Location = new System.Drawing.Point(162, 15);
            this.ucRadioButton2.Name = "ucRadioButton2";
            this.ucRadioButton2.Size = new System.Drawing.Size(131, 43);
            this.ucRadioButton2.TabIndex = 60;
            this.ucRadioButton2.Tag = "OrderType";
            this.ucRadioButton2.TextValue = "空单";
            this.ucRadioButton2.CheckedChangeEvent += new System.EventHandler(this.ucRadioButton2_CheckedChangeEvent);
            // 
            // groupPanelExt4
            // 
            this.groupPanelExt4.Controls.Add(this.ucRadioButton1);
            this.groupPanelExt4.Controls.Add(this.ucRadioButton2);
            this.groupPanelExt4.Location = new System.Drawing.Point(555, 15);
            this.groupPanelExt4.Name = "groupPanelExt4";
            this.groupPanelExt4.Size = new System.Drawing.Size(316, 114);
            this.groupPanelExt4.TabIndex = 0;
            this.groupPanelExt4.TabStop = false;
            this.groupPanelExt4.Title = "开仓类型";
            this.groupPanelExt4.TitleTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            // 
            // switchActive
            // 
            this.switchActive.CheckedBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
            this.switchActive.CheckedSlideBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.switchActive.CheckedText = "禁用";
            this.switchActive.DisableBorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(192)))), ((int)(((byte)(192)))));
            this.switchActive.DisableSlideBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.switchActive.DisableSlideBorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.switchActive.DisableTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(192)))), ((int)(((byte)(192)))));
            this.switchActive.Font = new System.Drawing.Font("宋体", 11F, System.Drawing.FontStyle.Bold);
            this.switchActive.Location = new System.Drawing.Point(913, 15);
            this.switchActive.Name = "switchActive";
            this.switchActive.Size = new System.Drawing.Size(90, 30);
            this.switchActive.TabIndex = 59;
            this.switchActive.UnCheckedSlideBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.switchActive.UnCheckedSlideBorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.switchActive.UnCheckedText = "启用";
            this.switchActive.UnCheckedTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.switchActive.CheckedChanged += new WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventHandler(this.switchActive_CheckedChanged);
            // 
            // sbCloseNotSame
            // 
            this.sbCloseNotSame.CheckedBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
            this.sbCloseNotSame.CheckedSlideBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.sbCloseNotSame.CheckedText = "禁用";
            this.sbCloseNotSame.DisableBorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(192)))), ((int)(((byte)(192)))));
            this.sbCloseNotSame.DisableSlideBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.sbCloseNotSame.DisableSlideBorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.sbCloseNotSame.DisableTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(192)))), ((int)(((byte)(192)))));
            this.sbCloseNotSame.Font = new System.Drawing.Font("宋体", 11F, System.Drawing.FontStyle.Bold);
            this.sbCloseNotSame.Location = new System.Drawing.Point(263, 85);
            this.sbCloseNotSame.Name = "sbCloseNotSame";
            this.sbCloseNotSame.Size = new System.Drawing.Size(90, 30);
            this.sbCloseNotSame.TabIndex = 60;
            this.sbCloseNotSame.UnCheckedSlideBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.sbCloseNotSame.UnCheckedSlideBorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.sbCloseNotSame.UnCheckedText = "启用";
            this.sbCloseNotSame.UnCheckedTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.sbCloseNotSame.CheckedChanged += new WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventHandler(this.sbCloseNotSame_CheckedChanged);
            // 
            // txtProfit
            // 
            this.txtProfit.AutoSize = true;
            this.txtProfit.BackColor = System.Drawing.Color.IndianRed;
            this.txtProfit.Font = new System.Drawing.Font("Microsoft Sans Serif", 20.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(204)));
            this.txtProfit.Location = new System.Drawing.Point(13, 84);
            this.txtProfit.Name = "txtProfit";
            this.txtProfit.Size = new System.Drawing.Size(230, 31);
            this.txtProfit.TabIndex = 62;
            this.txtProfit.Text = "是否关闭反向订单";
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.BackColor = System.Drawing.Color.IndianRed;
            this.label2.Font = new System.Drawing.Font("Microsoft Sans Serif", 20.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(204)));
            this.label2.Location = new System.Drawing.Point(13, 23);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(122, 31);
            this.label2.TabIndex = 63;
            this.label2.Text = "策略频率";
            // 
            // OpenOrderCondition
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1072, 517);
            this.Controls.Add(this.switchActive);
            this.Controls.Add(this.groupPanelExt4);
            this.Controls.Add(this.label3);
            this.Controls.Add(this.txtStrategyName);
            this.Controls.Add(this.buttonExt1);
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
            this.groupPanelExt4.ResumeLayout(false);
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
        private HZH_Controls.Controls.UCCombox cbxTradeFrequency;
        private WinformControlLibraryExtension.ButtonExt buttonExt1;
        private HZH_Controls.Controls.TextBoxEx txtStrategyName;
        private System.Windows.Forms.Label label3;
        private HZH_Controls.Controls.UCRadioButton ucRadioButton1;
        private HZH_Controls.Controls.UCRadioButton ucRadioButton2;
        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt4;
        private WinformControlLibraryExtension.SwitchButtonExt switchActive;
        private WinformControlLibraryExtension.SwitchButtonExt sbCloseNotSame;
        private System.Windows.Forms.Label txtProfit;
        private System.Windows.Forms.Label label2;
    }
}