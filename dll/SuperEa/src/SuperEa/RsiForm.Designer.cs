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
            this.buttonExt1 = new WinformControlLibraryExtension.ButtonExt();
            this.textBoxEx1 = new HZH_Controls.Controls.TextBoxEx();
            this.textBoxEx2 = new HZH_Controls.Controls.TextBoxEx();
            this.groupPanelExt2.SuspendLayout();
            this.SuspendLayout();
            // 
            // groupPanelExt1
            // 
            this.groupPanelExt1.Location = new System.Drawing.Point(66, 9);
            this.groupPanelExt1.Name = "groupPanelExt1";
            this.groupPanelExt1.Size = new System.Drawing.Size(385, 141);
            this.groupPanelExt1.TabIndex = 0;
            this.groupPanelExt1.TabStop = false;
            this.groupPanelExt1.Title = "超买超卖";
            this.groupPanelExt1.TitleTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            // 
            // groupPanelExt2
            // 
            this.groupPanelExt2.Controls.Add(this.textBoxEx2);
            this.groupPanelExt2.Controls.Add(this.textBoxEx1);
            this.groupPanelExt2.Controls.Add(this.buttonExt1);
            this.groupPanelExt2.Location = new System.Drawing.Point(66, 183);
            this.groupPanelExt2.Name = "groupPanelExt2";
            this.groupPanelExt2.Size = new System.Drawing.Size(591, 216);
            this.groupPanelExt2.TabIndex = 0;
            this.groupPanelExt2.TabStop = false;
            this.groupPanelExt2.Title = "突破进场";
            this.groupPanelExt2.TitleTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            // 
            // buttonExt1
            // 
            this.buttonExt1.Animation.Options.AllTransformTime = 250D;
            this.buttonExt1.Animation.Options.Data = null;
            this.buttonExt1.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt1.FlatAppearance.BorderSize = 0;
            this.buttonExt1.Location = new System.Drawing.Point(31, 21);
            this.buttonExt1.Name = "buttonExt1";
            this.buttonExt1.Size = new System.Drawing.Size(74, 32);
            this.buttonExt1.TabIndex = 0;
            this.buttonExt1.Text = "buttonExt1";
            this.buttonExt1.UseVisualStyleBackColor = true;
            // 
            // textBoxEx1
            // 
            this.textBoxEx1.DecLength = 2;
            this.textBoxEx1.InputType = HZH_Controls.TextInputType.NotControl;
            this.textBoxEx1.Location = new System.Drawing.Point(130, 28);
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
            this.textBoxEx1.Size = new System.Drawing.Size(92, 21);
            this.textBoxEx1.TabIndex = 1;
            // 
            // textBoxEx2
            // 
            this.textBoxEx2.DecLength = 2;
            this.textBoxEx2.InputType = HZH_Controls.TextInputType.NotControl;
            this.textBoxEx2.Location = new System.Drawing.Point(330, 28);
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
            this.groupPanelExt2.ResumeLayout(false);
            this.groupPanelExt2.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt1;
        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt2;
        private WinformControlLibraryExtension.ButtonExt buttonExt1;
        private HZH_Controls.Controls.TextBoxEx textBoxEx2;
        private HZH_Controls.Controls.TextBoxEx textBoxEx1;
    }
}