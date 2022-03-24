namespace SuperEa
{
    partial class PositionsSet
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
            this.ucBtnExt1 = new HZH_Controls.Controls.UCBtnExt();
            this.ucBtnExt2 = new HZH_Controls.Controls.UCBtnExt();
            this.rbIsPercentage = new HZH_Controls.Controls.UCRadioButton();
            this.rbIsFixedPosition = new HZH_Controls.Controls.UCRadioButton();
            this.txtFixedPosition = new HZH_Controls.Controls.TextBoxEx();
            this.txtPercentage = new HZH_Controls.Controls.TextBoxEx();
            this.SuspendLayout();
            // 
            // ucBtnExt1
            // 
            this.ucBtnExt1.BackColor = System.Drawing.Color.White;
            this.ucBtnExt1.BtnBackColor = System.Drawing.Color.White;
            this.ucBtnExt1.BtnFont = new System.Drawing.Font("微软雅黑", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.ucBtnExt1.BtnForeColor = System.Drawing.Color.White;
            this.ucBtnExt1.BtnText = "确定";
            this.ucBtnExt1.ConerRadius = 5;
            this.ucBtnExt1.Cursor = System.Windows.Forms.Cursors.Hand;
            this.ucBtnExt1.EnabledMouseEffect = false;
            this.ucBtnExt1.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(59)))));
            this.ucBtnExt1.Font = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.ucBtnExt1.IsRadius = true;
            this.ucBtnExt1.IsShowRect = true;
            this.ucBtnExt1.IsShowTips = false;
            this.ucBtnExt1.Location = new System.Drawing.Point(95, 183);
            this.ucBtnExt1.Margin = new System.Windows.Forms.Padding(0);
            this.ucBtnExt1.Name = "ucBtnExt1";
            this.ucBtnExt1.RectColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(58)))));
            this.ucBtnExt1.RectWidth = 1;
            this.ucBtnExt1.Size = new System.Drawing.Size(130, 47);
            this.ucBtnExt1.TabIndex = 11;
            this.ucBtnExt1.TabStop = false;
            this.ucBtnExt1.TipsColor = System.Drawing.Color.FromArgb(((int)(((byte)(232)))), ((int)(((byte)(30)))), ((int)(((byte)(99)))));
            this.ucBtnExt1.TipsText = "";
            this.ucBtnExt1.BtnClick += new System.EventHandler(this.ucBtnExt1_BtnClick);
            // 
            // ucBtnExt2
            // 
            this.ucBtnExt2.BackColor = System.Drawing.Color.White;
            this.ucBtnExt2.BtnBackColor = System.Drawing.Color.White;
            this.ucBtnExt2.BtnFont = new System.Drawing.Font("微软雅黑", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.ucBtnExt2.BtnForeColor = System.Drawing.Color.White;
            this.ucBtnExt2.BtnText = "取消";
            this.ucBtnExt2.ConerRadius = 5;
            this.ucBtnExt2.Cursor = System.Windows.Forms.Cursors.Hand;
            this.ucBtnExt2.EnabledMouseEffect = false;
            this.ucBtnExt2.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(59)))));
            this.ucBtnExt2.Font = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.ucBtnExt2.IsRadius = true;
            this.ucBtnExt2.IsShowRect = true;
            this.ucBtnExt2.IsShowTips = false;
            this.ucBtnExt2.Location = new System.Drawing.Point(266, 183);
            this.ucBtnExt2.Margin = new System.Windows.Forms.Padding(0);
            this.ucBtnExt2.Name = "ucBtnExt2";
            this.ucBtnExt2.RectColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(58)))));
            this.ucBtnExt2.RectWidth = 1;
            this.ucBtnExt2.Size = new System.Drawing.Size(130, 47);
            this.ucBtnExt2.TabIndex = 12;
            this.ucBtnExt2.TabStop = false;
            this.ucBtnExt2.TipsColor = System.Drawing.Color.FromArgb(((int)(((byte)(232)))), ((int)(((byte)(30)))), ((int)(((byte)(99)))));
            this.ucBtnExt2.TipsText = "";
            this.ucBtnExt2.BtnClick += new System.EventHandler(this.ucBtnExt2_BtnClick);
            // 
            // rbIsPercentage
            // 
            this.rbIsPercentage.Checked = false;
            this.rbIsPercentage.GroupName = null;
            this.rbIsPercentage.Location = new System.Drawing.Point(132, 122);
            this.rbIsPercentage.Name = "rbIsPercentage";
            this.rbIsPercentage.Size = new System.Drawing.Size(118, 21);
            this.rbIsPercentage.TabIndex = 12;
            this.rbIsPercentage.TextValue = "固定百分比";
            // 
            // rbIsFixedPosition
            // 
            this.rbIsFixedPosition.Checked = false;
            this.rbIsFixedPosition.GroupName = null;
            this.rbIsFixedPosition.Location = new System.Drawing.Point(132, 63);
            this.rbIsFixedPosition.Name = "rbIsFixedPosition";
            this.rbIsFixedPosition.Size = new System.Drawing.Size(118, 21);
            this.rbIsFixedPosition.TabIndex = 11;
            this.rbIsFixedPosition.TextValue = "固定仓位";
            // 
            // txtFixedPosition
            // 
            this.txtFixedPosition.DecLength = 2;
            this.txtFixedPosition.InputType = HZH_Controls.TextInputType.NotControl;
            this.txtFixedPosition.Location = new System.Drawing.Point(296, 63);
            this.txtFixedPosition.MaxValue = new decimal(new int[] {
            1000000,
            0,
            0,
            0});
            this.txtFixedPosition.MinValue = new decimal(new int[] {
            1000000,
            0,
            0,
            -2147483648});
            this.txtFixedPosition.MyRectangle = new System.Drawing.Rectangle(0, 0, 0, 0);
            this.txtFixedPosition.Name = "txtFixedPosition";
            this.txtFixedPosition.OldText = null;
            this.txtFixedPosition.PromptColor = System.Drawing.Color.Gray;
            this.txtFixedPosition.PromptFont = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.txtFixedPosition.PromptText = "";
            this.txtFixedPosition.RegexPattern = "";
            this.txtFixedPosition.Size = new System.Drawing.Size(100, 21);
            this.txtFixedPosition.TabIndex = 9;
            // 
            // txtPercentage
            // 
            this.txtPercentage.DecLength = 2;
            this.txtPercentage.InputType = HZH_Controls.TextInputType.NotControl;
            this.txtPercentage.Location = new System.Drawing.Point(296, 122);
            this.txtPercentage.MaxValue = new decimal(new int[] {
            1000000,
            0,
            0,
            0});
            this.txtPercentage.MinValue = new decimal(new int[] {
            1000000,
            0,
            0,
            -2147483648});
            this.txtPercentage.MyRectangle = new System.Drawing.Rectangle(0, 0, 0, 0);
            this.txtPercentage.Name = "txtPercentage";
            this.txtPercentage.OldText = null;
            this.txtPercentage.PromptColor = System.Drawing.Color.Gray;
            this.txtPercentage.PromptFont = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.txtPercentage.PromptText = "";
            this.txtPercentage.RegexPattern = "";
            this.txtPercentage.Size = new System.Drawing.Size(100, 21);
            this.txtPercentage.TabIndex = 10;
            // 
            // PositionsSet
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(488, 311);
            this.Controls.Add(this.rbIsPercentage);
            this.Controls.Add(this.ucBtnExt2);
            this.Controls.Add(this.rbIsFixedPosition);
            this.Controls.Add(this.txtFixedPosition);
            this.Controls.Add(this.ucBtnExt1);
            this.Controls.Add(this.txtPercentage);
            this.Name = "PositionsSet";
            this.Text = "仓位设置";
            this.Load += new System.EventHandler(this.PositionsSet_Load);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion
        private HZH_Controls.Controls.UCBtnExt ucBtnExt1;
        private HZH_Controls.Controls.UCBtnExt ucBtnExt2;
        private HZH_Controls.Controls.UCRadioButton rbIsPercentage;
        private HZH_Controls.Controls.UCRadioButton rbIsFixedPosition;
        private HZH_Controls.Controls.TextBoxEx txtFixedPosition;
        private HZH_Controls.Controls.TextBoxEx txtPercentage;
    }
}