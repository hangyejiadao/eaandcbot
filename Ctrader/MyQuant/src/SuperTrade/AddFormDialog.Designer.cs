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
            this.txtMaxAddCount = new HZH_Controls.Controls.TextBoxEx();
            this.userLabel3 = new Common.UserControls.UserLabel();
            this.userLabel5 = new Common.UserControls.UserLabel();
            this.userLabel2 = new Common.UserControls.UserLabel();
            this.txtStartPoint = new HZH_Controls.Controls.TextBoxEx();
            this.isActive = new HZH_Controls.Controls.UCSwitch();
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
            this.buttonExt2.Location = new System.Drawing.Point(788, 602);
            this.buttonExt2.Margin = new System.Windows.Forms.Padding(4, 4, 4, 4);
            this.buttonExt2.Name = "buttonExt2";
            this.buttonExt2.Size = new System.Drawing.Size(117, 57);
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
            this.buttonExt1.Location = new System.Drawing.Point(631, 602);
            this.buttonExt1.Margin = new System.Windows.Forms.Padding(4, 4, 4, 4);
            this.buttonExt1.Name = "buttonExt1";
            this.buttonExt1.Size = new System.Drawing.Size(117, 57);
            this.buttonExt1.TabIndex = 1;
            this.buttonExt1.Text = "确认";
            this.buttonExt1.UseVisualStyleBackColor = true;
            this.buttonExt1.Click += new System.EventHandler(this.buttonExt1_Click);
            // 
            // groupPanelExt1
            // 
            this.groupPanelExt1.Controls.Add(this.txtMaxAddCount);
            this.groupPanelExt1.Controls.Add(this.userLabel3);
            this.groupPanelExt1.Controls.Add(this.userLabel5);
            this.groupPanelExt1.Controls.Add(this.userLabel2);
            this.groupPanelExt1.Controls.Add(this.txtStartPoint);
            this.groupPanelExt1.Controls.Add(this.isActive);
            this.groupPanelExt1.Controls.Add(this.userLabel1);
            this.groupPanelExt1.Controls.Add(this.txtAddPositionInterval);
            this.groupPanelExt1.Location = new System.Drawing.Point(78, 57);
            this.groupPanelExt1.Name = "groupPanelExt1";
            this.groupPanelExt1.Size = new System.Drawing.Size(813, 462);
            this.groupPanelExt1.TabIndex = 0;
            this.groupPanelExt1.TabStop = false;
            this.groupPanelExt1.Title = "逆势加仓";
            this.groupPanelExt1.TitleTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            // 
            // txtMaxAddCount
            // 
            this.txtMaxAddCount.DecLength = 2;
            this.txtMaxAddCount.InputType = HZH_Controls.TextInputType.NotControl;
            this.txtMaxAddCount.Location = new System.Drawing.Point(334, 249);
            this.txtMaxAddCount.Margin = new System.Windows.Forms.Padding(4, 4, 4, 4);
            this.txtMaxAddCount.MaxValue = new decimal(new int[] {
            1000000,
            0,
            0,
            0});
            this.txtMaxAddCount.MinValue = new decimal(new int[] {
            1000000,
            0,
            0,
            -2147483648});
            this.txtMaxAddCount.MyRectangle = new System.Drawing.Rectangle(0, 0, 0, 0);
            this.txtMaxAddCount.Name = "txtMaxAddCount";
            this.txtMaxAddCount.OldText = null;
            this.txtMaxAddCount.PromptColor = System.Drawing.Color.Gray;
            this.txtMaxAddCount.PromptFont = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.txtMaxAddCount.PromptText = "";
            this.txtMaxAddCount.RegexPattern = "";
            this.txtMaxAddCount.Size = new System.Drawing.Size(131, 23);
            this.txtMaxAddCount.TabIndex = 14;
            // 
            // userLabel3
            // 
            this.userLabel3.LabelText = "最大层数";
            this.userLabel3.Location = new System.Drawing.Point(127, 249);
            this.userLabel3.Margin = new System.Windows.Forms.Padding(5, 6, 5, 6);
            this.userLabel3.Name = "userLabel3";
            this.userLabel3.Size = new System.Drawing.Size(149, 48);
            this.userLabel3.TabIndex = 13;
            // 
            // userLabel5
            // 
            this.userLabel5.LabelText = "开关";
            this.userLabel5.Location = new System.Drawing.Point(127, 4);
            this.userLabel5.Margin = new System.Windows.Forms.Padding(5, 6, 5, 6);
            this.userLabel5.Name = "userLabel5";
            this.userLabel5.Size = new System.Drawing.Size(149, 48);
            this.userLabel5.TabIndex = 12;
            // 
            // userLabel2
            // 
            this.userLabel2.LabelText = "开始点数";
            this.userLabel2.Location = new System.Drawing.Point(127, 154);
            this.userLabel2.Margin = new System.Windows.Forms.Padding(5, 6, 5, 6);
            this.userLabel2.Name = "userLabel2";
            this.userLabel2.Size = new System.Drawing.Size(149, 48);
            this.userLabel2.TabIndex = 7;
            // 
            // txtStartPoint
            // 
            this.txtStartPoint.DecLength = 2;
            this.txtStartPoint.InputType = HZH_Controls.TextInputType.NotControl;
            this.txtStartPoint.Location = new System.Drawing.Point(334, 154);
            this.txtStartPoint.Margin = new System.Windows.Forms.Padding(4, 4, 4, 4);
            this.txtStartPoint.MaxValue = new decimal(new int[] {
            1000000,
            0,
            0,
            0});
            this.txtStartPoint.MinValue = new decimal(new int[] {
            1000000,
            0,
            0,
            -2147483648});
            this.txtStartPoint.MyRectangle = new System.Drawing.Rectangle(0, 0, 0, 0);
            this.txtStartPoint.Name = "txtStartPoint";
            this.txtStartPoint.OldText = null;
            this.txtStartPoint.PromptColor = System.Drawing.Color.Gray;
            this.txtStartPoint.PromptFont = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.txtStartPoint.PromptText = "";
            this.txtStartPoint.RegexPattern = "";
            this.txtStartPoint.Size = new System.Drawing.Size(131, 23);
            this.txtStartPoint.TabIndex = 6;
            // 
            // isActive
            // 
            this.isActive.BackColor = System.Drawing.Color.Transparent;
            this.isActive.Checked = false;
            this.isActive.FalseColor = System.Drawing.Color.FromArgb(((int)(((byte)(189)))), ((int)(((byte)(189)))), ((int)(((byte)(189)))));
            this.isActive.FalseTextColr = System.Drawing.Color.White;
            this.isActive.Location = new System.Drawing.Point(334, 4);
            this.isActive.Margin = new System.Windows.Forms.Padding(4, 4, 4, 4);
            this.isActive.Name = "isActive";
            this.isActive.Size = new System.Drawing.Size(97, 44);
            this.isActive.SwitchType = HZH_Controls.Controls.SwitchType.Ellipse;
            this.isActive.TabIndex = 5;
            this.isActive.Texts = null;
            this.isActive.TrueColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(59)))));
            this.isActive.TrueTextColr = System.Drawing.Color.White;
            // 
            // userLabel1
            // 
            this.userLabel1.LabelText = "加仓间隔";
            this.userLabel1.Location = new System.Drawing.Point(127, 71);
            this.userLabel1.Margin = new System.Windows.Forms.Padding(5, 6, 5, 6);
            this.userLabel1.Name = "userLabel1";
            this.userLabel1.Size = new System.Drawing.Size(149, 48);
            this.userLabel1.TabIndex = 1;
            // 
            // txtAddPositionInterval
            // 
            this.txtAddPositionInterval.DecLength = 2;
            this.txtAddPositionInterval.InputType = HZH_Controls.TextInputType.NotControl;
            this.txtAddPositionInterval.Location = new System.Drawing.Point(334, 71);
            this.txtAddPositionInterval.Margin = new System.Windows.Forms.Padding(4, 4, 4, 4);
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
            this.txtAddPositionInterval.Size = new System.Drawing.Size(131, 23);
            this.txtAddPositionInterval.TabIndex = 0;
            // 
            // AddFormDialog
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1029, 670);
            this.Controls.Add(this.buttonExt2);
            this.Controls.Add(this.buttonExt1);
            this.Controls.Add(this.groupPanelExt1);
            this.Margin = new System.Windows.Forms.Padding(4, 4, 4, 4);
            this.Name = "AddFormDialog";
            this.Text = "AddFormDialog";
            this.Load += new System.EventHandler(this.AddFormDialog_Load);
            this.groupPanelExt1.ResumeLayout(false);
            this.groupPanelExt1.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt1;
        private HZH_Controls.Controls.TextBoxEx txtAddPositionInterval;
        private Common.UserControls.UserLabel userLabel1;
        private WinformControlLibraryExtension.ButtonExt buttonExt1;
        private WinformControlLibraryExtension.ButtonExt buttonExt2;
        private HZH_Controls.Controls.UCSwitch isActive;
        private Common.UserControls.UserLabel userLabel2;
        private HZH_Controls.Controls.TextBoxEx txtStartPoint;
        private Common.UserControls.UserLabel userLabel5;
        private HZH_Controls.Controls.TextBoxEx txtMaxAddCount;
        private Common.UserControls.UserLabel userLabel3;
    }
}