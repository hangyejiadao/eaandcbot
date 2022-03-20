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
            this.buttonExt1 = new WinformControlLibraryExtension.ButtonExt();
            this.btnRsi = new WinformControlLibraryExtension.ButtonExt();
            this.groupPanelExt1.SuspendLayout();
            this.groupPanelExt2.SuspendLayout();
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
            this.btnLine.BackColor = System.Drawing.Color.OliveDrab;
            this.btnLine.FlatAppearance.BorderSize = 0;
            this.btnLine.Location = new System.Drawing.Point(159, 15);
            this.btnLine.Name = "btnLine";
            this.btnLine.Size = new System.Drawing.Size(100, 40);
            this.btnLine.TabIndex = 1;
            this.btnLine.Text = "画线面板";
            this.btnLine.UseVisualStyleBackColor = true;
            this.btnLine.Click += new System.EventHandler(this.btnLine_Click);
            // 
            // btnMoveAverage
            // 
            this.btnMoveAverage.Animation.Options.AllTransformTime = 250D;
            this.btnMoveAverage.Animation.Options.Data = null;
            this.btnMoveAverage.BackColor = System.Drawing.Color.OliveDrab;
            this.btnMoveAverage.FlatAppearance.BorderSize = 0;
            this.btnMoveAverage.Location = new System.Drawing.Point(19, 15);
            this.btnMoveAverage.Name = "btnMoveAverage";
            this.btnMoveAverage.Size = new System.Drawing.Size(100, 40);
            this.btnMoveAverage.TabIndex = 0;
            this.btnMoveAverage.Text = "均线";
            this.btnMoveAverage.UseVisualStyleBackColor = true;
            this.btnMoveAverage.Click += new System.EventHandler(this.btnMoveAverage_Click);
            // 
            // groupPanelExt2
            // 
            this.groupPanelExt2.Controls.Add(this.buttonExt1);
            this.groupPanelExt2.Controls.Add(this.btnRsi);
            this.groupPanelExt2.Location = new System.Drawing.Point(47, 146);
            this.groupPanelExt2.Name = "groupPanelExt2";
            this.groupPanelExt2.Size = new System.Drawing.Size(457, 120);
            this.groupPanelExt2.TabIndex = 0;
            this.groupPanelExt2.TabStop = false;
            this.groupPanelExt2.Title = "震荡类";
            this.groupPanelExt2.TitleTextColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            // 
            // buttonExt1
            // 
            this.buttonExt1.Animation.Options.AllTransformTime = 250D;
            this.buttonExt1.Animation.Options.Data = null;
            this.buttonExt1.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt1.FlatAppearance.BorderSize = 0;
            this.buttonExt1.Location = new System.Drawing.Point(159, 13);
            this.buttonExt1.Name = "buttonExt1";
            this.buttonExt1.Size = new System.Drawing.Size(100, 40);
            this.buttonExt1.TabIndex = 1;
            this.buttonExt1.Text = "Macd";
            this.buttonExt1.UseVisualStyleBackColor = true;
            this.buttonExt1.Click += new System.EventHandler(this.buttonExt1_Click);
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
            // OpenOrderCondition
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(549, 337);
            this.Controls.Add(this.groupPanelExt2);
            this.Controls.Add(this.groupPanelExt1);
            this.Name = "OpenOrderCondition";
            this.Text = "OpenOrderCondition";
            this.Load += new System.EventHandler(this.OpenOrderCondition_Load);
            this.groupPanelExt1.ResumeLayout(false);
            this.groupPanelExt2.ResumeLayout(false);
            this.ResumeLayout(false);

        }

        #endregion

        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt1;
        private WinformControlLibraryExtension.ButtonExt btnMoveAverage;
        private WinformControlLibraryExtension.GroupPanelExt groupPanelExt2;
        private WinformControlLibraryExtension.ButtonExt btnRsi;
        private WinformControlLibraryExtension.ButtonExt buttonExt1;
        private WinformControlLibraryExtension.ButtonExt btnLine;
    }
}