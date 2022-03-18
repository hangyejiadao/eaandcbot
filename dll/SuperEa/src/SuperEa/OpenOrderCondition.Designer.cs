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
            this.btnMoveAverage = new WinformControlLibraryExtension.ButtonExt();
            this.groupPanelExt2 = new WinformControlLibraryExtension.GroupPanelExt();
            this.btnRsi = new WinformControlLibraryExtension.ButtonExt();
            this.groupPanelExt1.SuspendLayout();
            this.groupPanelExt2.SuspendLayout();
            this.SuspendLayout();
            // 
            // groupPanelExt1
            // 
            this.groupPanelExt1.Controls.Add(this.btnMoveAverage);
            this.groupPanelExt1.Location = new System.Drawing.Point(47, 9);
            this.groupPanelExt1.Name = "groupPanelExt1";
            this.groupPanelExt1.Size = new System.Drawing.Size(468, 187);
            this.groupPanelExt1.TabIndex = 0;
            this.groupPanelExt1.TabStop = false;
            this.groupPanelExt1.Title = "趋势类";
            this.groupPanelExt1.TitleTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            // 
            // btnMoveAverage
            // 
            this.btnMoveAverage.Animation.Options.AllTransformTime = 250D;
            this.btnMoveAverage.Animation.Options.Data = null;
            this.btnMoveAverage.BackColor = System.Drawing.Color.OliveDrab;
            this.btnMoveAverage.FlatAppearance.BorderSize = 0;
            this.btnMoveAverage.Location = new System.Drawing.Point(33, 22);
            this.btnMoveAverage.Name = "btnMoveAverage";
            this.btnMoveAverage.Size = new System.Drawing.Size(100, 40);
            this.btnMoveAverage.TabIndex = 0;
            this.btnMoveAverage.Text = "均线";
            this.btnMoveAverage.UseVisualStyleBackColor = true;
            this.btnMoveAverage.Click += new System.EventHandler(this.btnMoveAverage_Click);
            // 
            // groupPanelExt2
            // 
            this.groupPanelExt2.Controls.Add(this.btnRsi);
            this.groupPanelExt2.Location = new System.Drawing.Point(47, 212);
            this.groupPanelExt2.Name = "groupPanelExt2";
            this.groupPanelExt2.Size = new System.Drawing.Size(468, 187);
            this.groupPanelExt2.TabIndex = 0;
            this.groupPanelExt2.TabStop = false;
            this.groupPanelExt2.Title = "震荡类";
            this.groupPanelExt2.TitleTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            // 
            // btnRsi
            // 
            this.btnRsi.Animation.Options.AllTransformTime = 250D;
            this.btnRsi.Animation.Options.Data = null;
            this.btnRsi.BackColor = System.Drawing.Color.OliveDrab;
            this.btnRsi.FlatAppearance.BorderSize = 0;
            this.btnRsi.Location = new System.Drawing.Point(33, 48);
            this.btnRsi.Name = "btnRsi";
            this.btnRsi.Size = new System.Drawing.Size(100, 40);
            this.btnRsi.TabIndex = 0;
            this.btnRsi.Text = "Rsi";
            this.btnRsi.UseVisualStyleBackColor = true;
            this.btnRsi.Click += new System.EventHandler(this.btnRsi_Click);
            // 
            // OpenOrderCondition
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(587, 609);
            this.Controls.Add(this.groupPanelExt2);
            this.Controls.Add(this.groupPanelExt1);
            this.Name = "OpenOrderCondition";
            this.Text = "OpenOrderCondition";
            this.groupPanelExt1.ResumeLayout(false);
            this.groupPanelExt2.ResumeLayout(false);
            this.ResumeLayout(false);

        }

        #endregion

        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt1;
        private WinformControlLibraryExtension.ButtonExt btnMoveAverage;
        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt2;
        private WinformControlLibraryExtension.ButtonExt btnRsi;
    }
}