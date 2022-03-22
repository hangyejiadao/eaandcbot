namespace SuperEa
{
    partial class TestForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.colorExt1 = new WinformControlLibraryExtension.ColorExt();
            this.SuspendLayout();
            // 
            // colorExt1
            // 
            this.colorExt1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.colorExt1.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(192)))), ((int)(((byte)(192)))));
            // 
            // 
            // 
            this.colorExt1.ColorPicker.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.colorExt1.ColorPicker.BottomBarBtnForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.colorExt1.ColorPicker.ColorValue = System.Drawing.Color.Empty;
            this.colorExt1.ColorPicker.CurrentTextForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(105)))), ((int)(((byte)(105)))), ((int)(((byte)(105)))));
            this.colorExt1.ColorPicker.CustomSelectLineColor = System.Drawing.Color.FromArgb(((int)(((byte)(107)))), ((int)(((byte)(142)))), ((int)(((byte)(35)))));
            this.colorExt1.ColorPicker.Location = new System.Drawing.Point(0, 0);
            this.colorExt1.ColorPicker.Name = "";
            this.colorExt1.ColorPicker.TabIndex = 0;
            this.colorExt1.ColorPicker.TabStop = false;
            this.colorExt1.Font = new System.Drawing.Font("微软雅黑", 9F);
            this.colorExt1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(105)))), ((int)(((byte)(105)))), ((int)(((byte)(105)))));
            this.colorExt1.Location = new System.Drawing.Point(218, 166);
            this.colorExt1.Name = "colorExt1";
            this.colorExt1.Size = new System.Drawing.Size(130, 24);
            this.colorExt1.TabIndex = 0;
            // 
            // TestForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(800, 450);
            this.Controls.Add(this.colorExt1);
            this.Name = "TestForm";
            this.Text = "TestForm";
            this.Load += new System.EventHandler(this.TestForm_Load);
            this.ResumeLayout(false);

        }

        #endregion

        private WinformControlLibraryExtension.ColorExt colorExt1;
    }
}