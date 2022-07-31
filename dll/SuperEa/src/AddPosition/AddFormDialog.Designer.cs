namespace AddPosition {
    partial class AddFormDialog {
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
            this.buttonExt2 = new WinformControlLibraryExtension.ButtonExt();
            this.buttonExt1 = new WinformControlLibraryExtension.ButtonExt();
            this.groupPanelExt1 = new WinformControlLibraryExtension.GroupPanelExt();
            this.ucSwitch1 = new HZH_Controls.Controls.UCSwitch();
            this.userLabel2 = new Common.UserControls.UserLabel();
            this.txtAddPositionCount = new HZH_Controls.Controls.TextBoxEx();
            this.userLabel1 = new Common.UserControls.UserLabel();
            this.txtAddPositionInterval = new HZH_Controls.Controls.TextBoxEx();
            this.groupPanelExt1.SuspendLayout();
            this.SuspendLayout();
            // 
            // buttonExt2
            // 
            this.buttonExt2.Animation.Options.AllTransformTime = 250D;
            this.buttonExt2.Animation.Options.Data = null;
            this.buttonExt2.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt2.FlatAppearance.BorderSize = 0;
            this.buttonExt2.Location = new System.Drawing.Point(702, 488);
            this.buttonExt2.Name = "buttonExt2";
            this.buttonExt2.Size = new System.Drawing.Size(100, 40);
            this.buttonExt2.TabIndex = 2;
            this.buttonExt2.Text = "取消";
            this.buttonExt2.UseVisualStyleBackColor = true;
            this.buttonExt2.Click += new System.EventHandler(this.buttonExt2_Click);
            // 
            // buttonExt1
            // 
            this.buttonExt1.Animation.Options.AllTransformTime = 250D;
            this.buttonExt1.Animation.Options.Data = null;
            this.buttonExt1.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt1.FlatAppearance.BorderSize = 0;
            this.buttonExt1.Location = new System.Drawing.Point(568, 488);
            this.buttonExt1.Name = "buttonExt1";
            this.buttonExt1.Size = new System.Drawing.Size(100, 40);
            this.buttonExt1.TabIndex = 1;
            this.buttonExt1.Text = "确认";
            this.buttonExt1.UseVisualStyleBackColor = true;
            this.buttonExt1.Click += new System.EventHandler(this.buttonExt1_Click);
            // 
            // groupPanelExt1
            // 
            this.groupPanelExt1.Controls.Add(this.ucSwitch1);
            this.groupPanelExt1.Controls.Add(this.userLabel2);
            this.groupPanelExt1.Controls.Add(this.txtAddPositionCount);
            this.groupPanelExt1.Controls.Add(this.userLabel1);
            this.groupPanelExt1.Controls.Add(this.txtAddPositionInterval);
            this.groupPanelExt1.Location = new System.Drawing.Point(67, 40);
            this.groupPanelExt1.Name = "groupPanelExt1";
            this.groupPanelExt1.Size = new System.Drawing.Size(725, 363);
            this.groupPanelExt1.TabIndex = 0;
            this.groupPanelExt1.TabStop = false;
            this.groupPanelExt1.Title = "逆势加仓";
            this.groupPanelExt1.TitleTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            // 
            // ucSwitch1
            // 
            this.ucSwitch1.BackColor = System.Drawing.Color.Transparent;
            this.ucSwitch1.Checked = false;
            this.ucSwitch1.FalseColor = System.Drawing.Color.FromArgb(((int)(((byte)(189)))), ((int)(((byte)(189)))), ((int)(((byte)(189)))));
            this.ucSwitch1.FalseTextColr = System.Drawing.Color.White;
            this.ucSwitch1.Location = new System.Drawing.Point(99, 40);
            this.ucSwitch1.Name = "ucSwitch1";
            this.ucSwitch1.Size = new System.Drawing.Size(83, 31);
            this.ucSwitch1.SwitchType = HZH_Controls.Controls.SwitchType.Ellipse;
            this.ucSwitch1.TabIndex = 5;
            this.ucSwitch1.Texts = null;
            this.ucSwitch1.TrueColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(59)))));
            this.ucSwitch1.TrueTextColr = System.Drawing.Color.White;
            // 
            // userLabel2
            // 
            this.userLabel2.LabelText = "加仓数量";
            this.userLabel2.Location = new System.Drawing.Point(99, 196);
            this.userLabel2.Name = "userLabel2";
            this.userLabel2.Size = new System.Drawing.Size(128, 34);
            this.userLabel2.TabIndex = 3;
            // 
            // txtAddPositionCount
            // 
            this.txtAddPositionCount.DecLength = 2;
            this.txtAddPositionCount.InputType = HZH_Controls.TextInputType.NotControl;
            this.txtAddPositionCount.Location = new System.Drawing.Point(277, 196);
            this.txtAddPositionCount.MaxValue = new decimal(new int[] {
            1000000,
            0,
            0,
            0});
            this.txtAddPositionCount.MinValue = new decimal(new int[] {
            1000000,
            0,
            0,
            -2147483648});
            this.txtAddPositionCount.MyRectangle = new System.Drawing.Rectangle(0, 0, 0, 0);
            this.txtAddPositionCount.Name = "txtAddPositionCount";
            this.txtAddPositionCount.OldText = null;
            this.txtAddPositionCount.PromptColor = System.Drawing.Color.Gray;
            this.txtAddPositionCount.PromptFont = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.txtAddPositionCount.PromptText = "";
            this.txtAddPositionCount.RegexPattern = "";
            this.txtAddPositionCount.Size = new System.Drawing.Size(113, 21);
            this.txtAddPositionCount.TabIndex = 2;
            // 
            // userLabel1
            // 
            this.userLabel1.LabelText = "加仓间隔";
            this.userLabel1.Location = new System.Drawing.Point(99, 124);
            this.userLabel1.Name = "userLabel1";
            this.userLabel1.Size = new System.Drawing.Size(128, 34);
            this.userLabel1.TabIndex = 1;
            // 
            // txtAddPositionInterval
            // 
            this.txtAddPositionInterval.DecLength = 2;
            this.txtAddPositionInterval.InputType = HZH_Controls.TextInputType.NotControl;
            this.txtAddPositionInterval.Location = new System.Drawing.Point(277, 124);
            this.txtAddPositionInterval.MaxValue = new decimal(new int[] {
            1000000,
            0,
            0,
            0});
            this.txtAddPositionInterval.MinValue = new decimal(new int[] {
            1000000,
            0,
            0,
            -2147483648});
            this.txtAddPositionInterval.MyRectangle = new System.Drawing.Rectangle(0, 0, 0, 0);
            this.txtAddPositionInterval.Name = "txtAddPositionInterval";
            this.txtAddPositionInterval.OldText = null;
            this.txtAddPositionInterval.PromptColor = System.Drawing.Color.Gray;
            this.txtAddPositionInterval.PromptFont = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.txtAddPositionInterval.PromptText = "";
            this.txtAddPositionInterval.RegexPattern = "";
            this.txtAddPositionInterval.Size = new System.Drawing.Size(113, 21);
            this.txtAddPositionInterval.TabIndex = 0;
            // 
            // AddFormDialog
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(853, 582);
            this.Controls.Add(this.buttonExt2);
            this.Controls.Add(this.buttonExt1);
            this.Controls.Add(this.groupPanelExt1);
            this.Name = "AddFormDialog";
            this.Text = "AddFormDialog";
            this.groupPanelExt1.ResumeLayout(false);
            this.groupPanelExt1.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt1;
        private HZH_Controls.Controls.TextBoxEx txtAddPositionInterval;
        private Common.UserControls.UserLabel userLabel1;
        private Common.UserControls.UserLabel userLabel2;
        private HZH_Controls.Controls.TextBoxEx txtAddPositionCount;
        private WinformControlLibraryExtension.ButtonExt buttonExt1;
        private WinformControlLibraryExtension.ButtonExt buttonExt2;
        private HZH_Controls.Controls.UCSwitch ucSwitch1;
    }
}