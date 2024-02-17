namespace SIngleHedge {
    partial class HedgeDialog {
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
            this.buttonExt3 = new WinformControlLibraryExtension.ButtonExt();
            this.SuspendLayout();
            // 
            // buttonExt2
            // 
            this.buttonExt2.Animation.Options.AllTransformTime = 250D;
            this.buttonExt2.Animation.Options.Data = null;
            this.buttonExt2.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt2.FlatAppearance.BorderSize = 0;
            this.buttonExt2.Location = new System.Drawing.Point(93, 28);
            this.buttonExt2.Name = "buttonExt2";
            this.buttonExt2.Size = new System.Drawing.Size(100, 40);
            this.buttonExt2.TabIndex = 1;
            this.buttonExt2.Text = "多单开关";
            this.buttonExt2.UseVisualStyleBackColor = true;
            this.buttonExt2.Click += new System.EventHandler(this.buttonExt2_Click);
            // 
            // buttonExt1
            // 
            this.buttonExt1.Animation.Options.AllTransformTime = 250D;
            this.buttonExt1.Animation.Options.Data = null;
            this.buttonExt1.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt1.FlatAppearance.BorderSize = 0;
            this.buttonExt1.Location = new System.Drawing.Point(93, 113);
            this.buttonExt1.Name = "buttonExt1";
            this.buttonExt1.Size = new System.Drawing.Size(100, 40);
            this.buttonExt1.TabIndex = 0;
            this.buttonExt1.Text = "开仓条件";
            this.buttonExt1.UseVisualStyleBackColor = true;
            this.buttonExt1.Click += new System.EventHandler(this.buttonExt1_Click);
            // 
            // buttonExt3
            // 
            this.buttonExt3.Animation.Options.AllTransformTime = 250D;
            this.buttonExt3.Animation.Options.Data = null;
            this.buttonExt3.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt3.FlatAppearance.BorderSize = 0;
            this.buttonExt3.Location = new System.Drawing.Point(265, 28);
            this.buttonExt3.Name = "buttonExt3";
            this.buttonExt3.Size = new System.Drawing.Size(100, 40);
            this.buttonExt3.TabIndex = 2;
            this.buttonExt3.Text = "多单开关";
            this.buttonExt3.UseVisualStyleBackColor = true;
            // 
            // HedgeDialog
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(420, 593);
            this.Controls.Add(this.buttonExt3);
            this.Controls.Add(this.buttonExt2);
            this.Controls.Add(this.buttonExt1);
            this.Name = "HedgeDialog";
            this.Text = "HedgeDialog";
            this.ResumeLayout(false);

        }

        #endregion

        private WinformControlLibraryExtension.ButtonExt buttonExt1;
        private WinformControlLibraryExtension.ButtonExt buttonExt2;
        private WinformControlLibraryExtension.ButtonExt buttonExt3;
    }
}