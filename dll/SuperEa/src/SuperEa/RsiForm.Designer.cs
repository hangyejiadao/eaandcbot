namespace SuperEa {
    partial class RsiForm {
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
            this.groupPanelExt2 = new WinformControlLibraryExtension.GroupPanelExt();
            this.textBoxEx1 = new HZH_Controls.Controls.TextBoxEx();
            this.ucSwitch1 = new HZH_Controls.Controls.UCSwitch();
            this.cbRsiApplyPrice = new HZH_Controls.Controls.UCCombox();
            this.textBoxEx2 = new HZH_Controls.Controls.TextBoxEx();
            this.groupPanelExt2.SuspendLayout();
            this.SuspendLayout();
            // 
            // groupPanelExt1
            // 
            this.groupPanelExt1.Location = new System.Drawing.Point(66, 9);
            this.groupPanelExt1.Name = "groupPanelExt1";
            this.groupPanelExt1.Size = new System.Drawing.Size(697, 162);
            this.groupPanelExt1.TabIndex = 0;
            this.groupPanelExt1.TabStop = false;
            this.groupPanelExt1.Title = "超买超卖";
            this.groupPanelExt1.TitleTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            // 
            // groupPanelExt2
            // 
            this.groupPanelExt2.Controls.Add(this.textBoxEx1);
            this.groupPanelExt2.Controls.Add(this.ucSwitch1);
            this.groupPanelExt2.Controls.Add(this.cbRsiApplyPrice);
            this.groupPanelExt2.Controls.Add(this.textBoxEx2);
            this.groupPanelExt2.Location = new System.Drawing.Point(66, 183);
            this.groupPanelExt2.Name = "groupPanelExt2";
            this.groupPanelExt2.Size = new System.Drawing.Size(697, 229);
            this.groupPanelExt2.TabIndex = 0;
            this.groupPanelExt2.TabStop = false;
            this.groupPanelExt2.Title = "突破进场";
            this.groupPanelExt2.TitleTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.groupPanelExt2.Click += new System.EventHandler(this.groupPanelExt2_Click);
            // 
            // textBoxEx1
            // 
            this.textBoxEx1.DecLength = 2;
            this.textBoxEx1.InputType = HZH_Controls.TextInputType.NotControl;
            this.textBoxEx1.Location = new System.Drawing.Point(327, 16);
            this.textBoxEx1.MaxValue = new decimal(new int[] {
            1000000,
            0,
            0,
            0});
            this.textBoxEx1.MinValue = new decimal(new int[] {
            1000000,
            0,
            0,
            -2147483648});
            this.textBoxEx1.MyRectangle = new System.Drawing.Rectangle(0, 0, 0, 0);
            this.textBoxEx1.Name = "textBoxEx1";
            this.textBoxEx1.OldText = null;
            this.textBoxEx1.PromptColor = System.Drawing.Color.Gray;
            this.textBoxEx1.PromptFont = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.textBoxEx1.PromptText = "";
            this.textBoxEx1.RegexPattern = "";
            this.textBoxEx1.Size = new System.Drawing.Size(100, 21);
            this.textBoxEx1.TabIndex = 5;
            // 
            // ucSwitch1
            // 
            this.ucSwitch1.BackColor = System.Drawing.Color.Transparent;
            this.ucSwitch1.Checked = false;
            this.ucSwitch1.FalseColor = System.Drawing.Color.FromArgb(((int)(((byte)(189)))), ((int)(((byte)(189)))), ((int)(((byte)(189)))));
            this.ucSwitch1.FalseTextColr = System.Drawing.Color.White;
            this.ucSwitch1.Location = new System.Drawing.Point(26, 10);
            this.ucSwitch1.Name = "ucSwitch1";
            this.ucSwitch1.Size = new System.Drawing.Size(83, 31);
            this.ucSwitch1.SwitchType = HZH_Controls.Controls.SwitchType.Ellipse;
            this.ucSwitch1.TabIndex = 4;
            this.ucSwitch1.Texts = new string[] {
        "关闭",
        "启用"};
            this.ucSwitch1.TrueColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(59)))));
            this.ucSwitch1.TrueTextColr = System.Drawing.Color.White;
            // 
            // cbRsiApplyPrice
            // 
            this.cbRsiApplyPrice.BackColor = System.Drawing.Color.Transparent;
            this.cbRsiApplyPrice.BackColorExt = System.Drawing.Color.FromArgb(((int)(((byte)(240)))), ((int)(((byte)(240)))), ((int)(((byte)(240)))));
            this.cbRsiApplyPrice.BoxStyle = System.Windows.Forms.ComboBoxStyle.DropDown;
            this.cbRsiApplyPrice.ConerRadius = 5;
            this.cbRsiApplyPrice.DropPanelHeight = -1;
            this.cbRsiApplyPrice.FillColor = System.Drawing.Color.White;
            this.cbRsiApplyPrice.Font = new System.Drawing.Font("微软雅黑", 12F);
            this.cbRsiApplyPrice.IsRadius = true;
            this.cbRsiApplyPrice.IsShowRect = true;
            this.cbRsiApplyPrice.ItemWidth = 70;
            this.cbRsiApplyPrice.Location = new System.Drawing.Point(489, 16);
            this.cbRsiApplyPrice.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            this.cbRsiApplyPrice.Name = "cbRsiApplyPrice";
            this.cbRsiApplyPrice.RectColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.cbRsiApplyPrice.RectWidth = 1;
            this.cbRsiApplyPrice.SelectedIndex = -1;
            this.cbRsiApplyPrice.SelectedValue = "";
            this.cbRsiApplyPrice.Size = new System.Drawing.Size(173, 32);
            this.cbRsiApplyPrice.Source = null;
            this.cbRsiApplyPrice.TabIndex = 3;
            this.cbRsiApplyPrice.TextValue = null;
            this.cbRsiApplyPrice.TriangleColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(59)))));
            // 
            // textBoxEx2
            // 
            this.textBoxEx2.DecLength = 2;
            this.textBoxEx2.InputType = HZH_Controls.TextInputType.NotControl;
            this.textBoxEx2.Location = new System.Drawing.Point(172, 16);
            this.textBoxEx2.MaxValue = new decimal(new int[] {
            1000000,
            0,
            0,
            0});
            this.textBoxEx2.MinValue = new decimal(new int[] {
            1000000,
            0,
            0,
            -2147483648});
            this.textBoxEx2.MyRectangle = new System.Drawing.Rectangle(0, 0, 0, 0);
            this.textBoxEx2.Name = "textBoxEx2";
            this.textBoxEx2.OldText = null;
            this.textBoxEx2.PromptColor = System.Drawing.Color.Gray;
            this.textBoxEx2.PromptFont = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.textBoxEx2.PromptText = "";
            this.textBoxEx2.RegexPattern = "";
            this.textBoxEx2.Size = new System.Drawing.Size(100, 21);
            this.textBoxEx2.TabIndex = 2;
            // 
            // RsiForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(800, 450);
            this.Controls.Add(this.groupPanelExt2);
            this.Controls.Add(this.groupPanelExt1);
            this.Name = "RsiForm";
            this.Text = "RsiForm";
            this.Load += new System.EventHandler(this.RsiForm_Load);
            this.groupPanelExt2.ResumeLayout(false);
            this.groupPanelExt2.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt1;
        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt2;
        private HZH_Controls.Controls.TextBoxEx textBoxEx2;
        private HZH_Controls.Controls.TextBoxEx textBoxEx1;
        private HZH_Controls.Controls.UCSwitch ucSwitch1;
        private HZH_Controls.Controls.UCCombox cbRsiApplyPrice;
    }
}