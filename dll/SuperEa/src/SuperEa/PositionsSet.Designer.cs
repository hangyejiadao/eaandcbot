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
            this.txtStopLoss = new HZH_Controls.Controls.TextBoxEx();
            this.label1 = new System.Windows.Forms.Label();
            this.label2 = new System.Windows.Forms.Label();
            this.txtProfitPoint = new HZH_Controls.Controls.TextBoxEx();
            this.ucBtnExt3 = new HZH_Controls.Controls.UCBtnExt();
            this.txtAllTp = new HZH_Controls.Controls.TextBoxEx();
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
            this.ucBtnExt1.Location = new System.Drawing.Point(38, 237);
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
            this.ucBtnExt2.Location = new System.Drawing.Point(209, 237);
            this.ucBtnExt2.Margin = new System.Windows.Forms.Padding(0);
            this.ucBtnExt2.Name = "ucBtnExt2";
            this.ucBtnExt2.RectColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(58)))));
            this.ucBtnExt2.RectWidth = 1;
            this.ucBtnExt2.Size = new System.Drawing.Size(130, 47);
            this.ucBtnExt2.TabIndex = 12;
            this.ucBtnExt2.TabStop = false;
            this.ucBtnExt2.TipsColor = System.Drawing.Color.FromArgb(((int)(((byte)(232)))), ((int)(((byte)(30)))), ((int)(((byte)(99)))));
            this.ucBtnExt2.TipsText = "";
            this.ucBtnExt2.BtnClick += new System.EventHandler(this.UcBtnExt2_BtnClick);
            // 
            // rbIsPercentage
            // 
            this.rbIsPercentage.Checked = false;
            this.rbIsPercentage.GroupName = null;
            this.rbIsPercentage.Location = new System.Drawing.Point(38, 80);
            this.rbIsPercentage.Name = "rbIsPercentage";
            this.rbIsPercentage.Size = new System.Drawing.Size(118, 21);
            this.rbIsPercentage.TabIndex = 12;
            this.rbIsPercentage.TextValue = "固定百分比";
            // 
            // rbIsFixedPosition
            // 
            this.rbIsFixedPosition.Checked = false;
            this.rbIsFixedPosition.GroupName = null;
            this.rbIsFixedPosition.Location = new System.Drawing.Point(38, 21);
            this.rbIsFixedPosition.Name = "rbIsFixedPosition";
            this.rbIsFixedPosition.Size = new System.Drawing.Size(118, 21);
            this.rbIsFixedPosition.TabIndex = 11;
            this.rbIsFixedPosition.TextValue = "固定仓位";
            // 
            // txtFixedPosition
            // 
            this.txtFixedPosition.DecLength = 2;
            this.txtFixedPosition.InputType = HZH_Controls.TextInputType.Number;
            this.txtFixedPosition.Location = new System.Drawing.Point(202, 21);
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
            this.txtPercentage.InputType = HZH_Controls.TextInputType.Number;
            this.txtPercentage.Location = new System.Drawing.Point(202, 80);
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
            // txtStopLoss
            // 
            this.txtStopLoss.DecLength = 2;
            this.txtStopLoss.InputType = HZH_Controls.TextInputType.Number;
            this.txtStopLoss.Location = new System.Drawing.Point(202, 136);
            this.txtStopLoss.MaxValue = new decimal(new int[] {
            1000000,
            0,
            0,
            0});
            this.txtStopLoss.MinValue = new decimal(new int[] {
            1000000,
            0,
            0,
            -2147483648});
            this.txtStopLoss.MyRectangle = new System.Drawing.Rectangle(0, 0, 0, 0);
            this.txtStopLoss.Name = "txtStopLoss";
            this.txtStopLoss.OldText = null;
            this.txtStopLoss.PromptColor = System.Drawing.Color.Gray;
            this.txtStopLoss.PromptFont = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.txtStopLoss.PromptText = "";
            this.txtStopLoss.RegexPattern = "";
            this.txtStopLoss.Size = new System.Drawing.Size(100, 21);
            this.txtStopLoss.TabIndex = 13;
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(36, 139);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(53, 12);
            this.label1.TabIndex = 14;
            this.label1.Text = "止损点数";
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(36, 188);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(53, 12);
            this.label2.TabIndex = 16;
            this.label2.Text = "止盈点数";
            // 
            // txtProfitPoint
            // 
            this.txtProfitPoint.DecLength = 2;
            this.txtProfitPoint.InputType = HZH_Controls.TextInputType.Number;
            this.txtProfitPoint.Location = new System.Drawing.Point(202, 185);
            this.txtProfitPoint.MaxValue = new decimal(new int[] {
            1000000,
            0,
            0,
            0});
            this.txtProfitPoint.MinValue = new decimal(new int[] {
            1000000,
            0,
            0,
            -2147483648});
            this.txtProfitPoint.MyRectangle = new System.Drawing.Rectangle(0, 0, 0, 0);
            this.txtProfitPoint.Name = "txtProfitPoint";
            this.txtProfitPoint.OldText = null;
            this.txtProfitPoint.PromptColor = System.Drawing.Color.Gray;
            this.txtProfitPoint.PromptFont = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.txtProfitPoint.PromptText = "";
            this.txtProfitPoint.RegexPattern = "";
            this.txtProfitPoint.Size = new System.Drawing.Size(100, 21);
            this.txtProfitPoint.TabIndex = 15;
            // 
            // ucBtnExt3
            // 
            this.ucBtnExt3.BackColor = System.Drawing.Color.White;
            this.ucBtnExt3.BtnBackColor = System.Drawing.Color.White;
            this.ucBtnExt3.BtnFont = new System.Drawing.Font("微软雅黑", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.ucBtnExt3.BtnForeColor = System.Drawing.Color.White;
            this.ucBtnExt3.BtnText = "设置统一止损";
            this.ucBtnExt3.ConerRadius = 5;
            this.ucBtnExt3.Cursor = System.Windows.Forms.Cursors.Hand;
            this.ucBtnExt3.EnabledMouseEffect = false;
            this.ucBtnExt3.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(59)))));
            this.ucBtnExt3.Font = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.ucBtnExt3.IsRadius = true;
            this.ucBtnExt3.IsShowRect = true;
            this.ucBtnExt3.IsShowTips = false;
            this.ucBtnExt3.Location = new System.Drawing.Point(362, 21);
            this.ucBtnExt3.Margin = new System.Windows.Forms.Padding(0);
            this.ucBtnExt3.Name = "ucBtnExt3";
            this.ucBtnExt3.RectColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(58)))));
            this.ucBtnExt3.RectWidth = 1;
            this.ucBtnExt3.Size = new System.Drawing.Size(130, 47);
            this.ucBtnExt3.TabIndex = 12;
            this.ucBtnExt3.TabStop = false;
            this.ucBtnExt3.TipsColor = System.Drawing.Color.FromArgb(((int)(((byte)(232)))), ((int)(((byte)(30)))), ((int)(((byte)(99)))));
            this.ucBtnExt3.TipsText = "";
            this.ucBtnExt3.BtnClick += new System.EventHandler(this.ucBtnExt3_BtnClickAsync);
            // 
            // txtAllTp
            // 
            this.txtAllTp.DecLength = 2;
            this.txtAllTp.InputType = HZH_Controls.TextInputType.Number;
            this.txtAllTp.Location = new System.Drawing.Point(533, 31);
            this.txtAllTp.MaxValue = new decimal(new int[] {
            1000000,
            0,
            0,
            0});
            this.txtAllTp.MinValue = new decimal(new int[] {
            1000000,
            0,
            0,
            -2147483648});
            this.txtAllTp.MyRectangle = new System.Drawing.Rectangle(0, 0, 0, 0);
            this.txtAllTp.Name = "txtAllTp";
            this.txtAllTp.OldText = null;
            this.txtAllTp.PromptColor = System.Drawing.Color.Gray;
            this.txtAllTp.PromptFont = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.txtAllTp.PromptText = "";
            this.txtAllTp.RegexPattern = "";
            this.txtAllTp.Size = new System.Drawing.Size(124, 21);
            this.txtAllTp.TabIndex = 17;
            // 
            // PositionsSet
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1190, 515);
            this.Controls.Add(this.txtAllTp);
            this.Controls.Add(this.ucBtnExt3);
            this.Controls.Add(this.label2);
            this.Controls.Add(this.txtProfitPoint);
            this.Controls.Add(this.label1);
            this.Controls.Add(this.txtStopLoss);
            this.Controls.Add(this.rbIsPercentage);
            this.Controls.Add(this.ucBtnExt2);
            this.Controls.Add(this.rbIsFixedPosition);
            this.Controls.Add(this.txtFixedPosition);
            this.Controls.Add(this.ucBtnExt1);
            this.Controls.Add(this.txtPercentage);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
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
        private HZH_Controls.Controls.TextBoxEx txtStopLoss;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.Label label2;
        private HZH_Controls.Controls.TextBoxEx txtProfitPoint;
        private HZH_Controls.Controls.UCBtnExt ucBtnExt3;
        private HZH_Controls.Controls.TextBoxEx txtAllTp;
    }
}