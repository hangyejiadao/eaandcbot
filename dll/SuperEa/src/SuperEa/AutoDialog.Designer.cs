namespace SuperEa {
    partial class AutoDialog {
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
            this.BidLabel = new System.Windows.Forms.Label();
            this.AskLabel = new System.Windows.Forms.Label();
            this.txtBalance = new System.Windows.Forms.Label();
            this.label6 = new System.Windows.Forms.Label();
            this.txtProfit = new System.Windows.Forms.Label();
            this.label4 = new System.Windows.Forms.Label();
            this.lblSymbol = new System.Windows.Forms.Label();
            this.btnSell = new HZH_Controls.Controls.UCBtnExt();
            this.btnBuy = new HZH_Controls.Controls.UCBtnExt();
            this.buttonExt5 = new WinformControlLibraryExtension.ButtonExt();
            this.buttonExt4 = new WinformControlLibraryExtension.ButtonExt();
            this.buttonExt3 = new WinformControlLibraryExtension.ButtonExt();
            this.buttonExt2 = new WinformControlLibraryExtension.ButtonExt();
            this.buttonExt7 = new WinformControlLibraryExtension.ButtonExt();
            this.btnIndicator = new WinformControlLibraryExtension.ButtonExt();
            this.buttonExt1 = new WinformControlLibraryExtension.ButtonExt();
            this.btnSaveConfig = new WinformControlLibraryExtension.ButtonExt();
            this.btnPositionSet = new WinformControlLibraryExtension.ButtonExt();
            this.btnOpenCondition = new WinformControlLibraryExtension.ButtonExt();
            this.mStrategyData = new HZH_Controls.Controls.UCDataGridView();
            this.buttonExt6 = new WinformControlLibraryExtension.ButtonExt();
            this.SuspendLayout();
            // 
            // BidLabel
            // 
            this.BidLabel.AutoSize = true;
            this.BidLabel.BackColor = System.Drawing.Color.CornflowerBlue;
            this.BidLabel.Font = new System.Drawing.Font("Microsoft Sans Serif", 20.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(204)));
            this.BidLabel.Location = new System.Drawing.Point(570, 18);
            this.BidLabel.Name = "BidLabel";
            this.BidLabel.Size = new System.Drawing.Size(112, 31);
            this.BidLabel.TabIndex = 36;
            this.BidLabel.Text = "1.14068";
            // 
            // AskLabel
            // 
            this.AskLabel.AutoSize = true;
            this.AskLabel.BackColor = System.Drawing.Color.IndianRed;
            this.AskLabel.Font = new System.Drawing.Font("Microsoft Sans Serif", 20.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(204)));
            this.AskLabel.Location = new System.Drawing.Point(322, 18);
            this.AskLabel.Name = "AskLabel";
            this.AskLabel.Size = new System.Drawing.Size(112, 31);
            this.AskLabel.TabIndex = 35;
            this.AskLabel.Text = "1.14068";
            // 
            // txtBalance
            // 
            this.txtBalance.BackColor = System.Drawing.Color.IndianRed;
            this.txtBalance.Font = new System.Drawing.Font("Microsoft Sans Serif", 20.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(204)));
            this.txtBalance.Location = new System.Drawing.Point(213, 99);
            this.txtBalance.Name = "txtBalance";
            this.txtBalance.Size = new System.Drawing.Size(112, 31);
            this.txtBalance.TabIndex = 47;
            // 
            // label6
            // 
            this.label6.Font = new System.Drawing.Font("宋体", 18F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.label6.Location = new System.Drawing.Point(66, 99);
            this.label6.Name = "label6";
            this.label6.Size = new System.Drawing.Size(74, 26);
            this.label6.TabIndex = 46;
            this.label6.Text = "余额:";
            // 
            // txtProfit
            // 
            this.txtProfit.AutoSize = true;
            this.txtProfit.BackColor = System.Drawing.Color.IndianRed;
            this.txtProfit.Font = new System.Drawing.Font("Microsoft Sans Serif", 20.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(204)));
            this.txtProfit.Location = new System.Drawing.Point(620, 104);
            this.txtProfit.Name = "txtProfit";
            this.txtProfit.Size = new System.Drawing.Size(112, 31);
            this.txtProfit.TabIndex = 45;
            this.txtProfit.Text = "1.14068";
            // 
            // label4
            // 
            this.label4.Font = new System.Drawing.Font("宋体", 18F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.label4.Location = new System.Drawing.Point(445, 104);
            this.label4.Name = "label4";
            this.label4.Size = new System.Drawing.Size(74, 26);
            this.label4.TabIndex = 43;
            this.label4.Text = "盈利:";
            // 
            // lblSymbol
            // 
            this.lblSymbol.AutoSize = true;
            this.lblSymbol.BackColor = System.Drawing.Color.Silver;
            this.lblSymbol.Font = new System.Drawing.Font("Microsoft Sans Serif", 14.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(204)));
            this.lblSymbol.Location = new System.Drawing.Point(66, 18);
            this.lblSymbol.Name = "lblSymbol";
            this.lblSymbol.Size = new System.Drawing.Size(48, 24);
            this.lblSymbol.TabIndex = 51;
            this.lblSymbol.Text = "品种";
            // 
            // btnSell
            // 
            this.btnSell.BackColor = System.Drawing.Color.White;
            this.btnSell.BtnBackColor = System.Drawing.Color.White;
            this.btnSell.BtnFont = new System.Drawing.Font("微软雅黑", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.btnSell.BtnForeColor = System.Drawing.Color.White;
            this.btnSell.BtnText = "Sell";
            this.btnSell.ConerRadius = 5;
            this.btnSell.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnSell.EnabledMouseEffect = false;
            this.btnSell.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(59)))));
            this.btnSell.Font = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.btnSell.IsRadius = true;
            this.btnSell.IsShowRect = true;
            this.btnSell.IsShowTips = false;
            this.btnSell.Location = new System.Drawing.Point(597, 156);
            this.btnSell.Margin = new System.Windows.Forms.Padding(0);
            this.btnSell.Name = "btnSell";
            this.btnSell.RectColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(58)))));
            this.btnSell.RectWidth = 1;
            this.btnSell.Size = new System.Drawing.Size(154, 38);
            this.btnSell.TabIndex = 53;
            this.btnSell.TabStop = false;
            this.btnSell.TipsColor = System.Drawing.Color.FromArgb(((int)(((byte)(232)))), ((int)(((byte)(30)))), ((int)(((byte)(99)))));
            this.btnSell.TipsText = "";
            this.btnSell.BtnClick += new System.EventHandler(this.btnSell_BtnClick);
            // 
            // btnBuy
            // 
            this.btnBuy.BackColor = System.Drawing.Color.White;
            this.btnBuy.BtnBackColor = System.Drawing.Color.White;
            this.btnBuy.BtnFont = new System.Drawing.Font("微软雅黑", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.btnBuy.BtnForeColor = System.Drawing.Color.White;
            this.btnBuy.BtnText = "Buy";
            this.btnBuy.ConerRadius = 5;
            this.btnBuy.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnBuy.EnabledMouseEffect = false;
            this.btnBuy.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(59)))));
            this.btnBuy.Font = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.btnBuy.IsRadius = true;
            this.btnBuy.IsShowRect = true;
            this.btnBuy.IsShowTips = false;
            this.btnBuy.Location = new System.Drawing.Point(210, 156);
            this.btnBuy.Margin = new System.Windows.Forms.Padding(0);
            this.btnBuy.Name = "btnBuy";
            this.btnBuy.RectColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(77)))), ((int)(((byte)(58)))));
            this.btnBuy.RectWidth = 1;
            this.btnBuy.Size = new System.Drawing.Size(154, 38);
            this.btnBuy.TabIndex = 52;
            this.btnBuy.TabStop = false;
            this.btnBuy.TipsColor = System.Drawing.Color.FromArgb(((int)(((byte)(232)))), ((int)(((byte)(30)))), ((int)(((byte)(99)))));
            this.btnBuy.TipsText = "";
            this.btnBuy.BtnClick += new System.EventHandler(this.btnBuy_BtnClick);
            // 
            // buttonExt5
            // 
            this.buttonExt5.Animation.Options.AllTransformTime = 250D;
            this.buttonExt5.Animation.Options.Data = null;
            this.buttonExt5.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt5.FlatAppearance.BorderSize = 0;
            this.buttonExt5.Location = new System.Drawing.Point(359, 875);
            this.buttonExt5.Name = "buttonExt5";
            this.buttonExt5.Size = new System.Drawing.Size(100, 32);
            this.buttonExt5.TabIndex = 50;
            this.buttonExt5.Text = "保存默认";
            this.buttonExt5.UseVisualStyleBackColor = true;
            this.buttonExt5.Click += new System.EventHandler(this.buttonExt5_Click);
            // 
            // buttonExt4
            // 
            this.buttonExt4.Animation.Options.AllTransformTime = 250D;
            this.buttonExt4.Animation.Options.Data = null;
            this.buttonExt4.Animation.ZoomValue = 4;
            this.buttonExt4.BackColor = System.Drawing.Color.LightCoral;
            this.buttonExt4.FlatAppearance.BorderSize = 0;
            this.buttonExt4.Location = new System.Drawing.Point(533, 226);
            this.buttonExt4.Name = "buttonExt4";
            this.buttonExt4.Size = new System.Drawing.Size(100, 32);
            this.buttonExt4.TabIndex = 49;
            this.buttonExt4.Text = "一键平仓";
            this.buttonExt4.Click += new System.EventHandler(this.buttonExt4_Click);
            // 
            // buttonExt3
            // 
            this.buttonExt3.Animation.Options.AllTransformTime = 250D;
            this.buttonExt3.Animation.Options.Data = null;
            this.buttonExt3.Animation.ZoomValue = 4;
            this.buttonExt3.BackColor = System.Drawing.Color.LightCoral;
            this.buttonExt3.FlatAppearance.BorderSize = 0;
            this.buttonExt3.Location = new System.Drawing.Point(359, 226);
            this.buttonExt3.Name = "buttonExt3";
            this.buttonExt3.Size = new System.Drawing.Size(100, 32);
            this.buttonExt3.TabIndex = 48;
            this.buttonExt3.Text = "全平空单";
            this.buttonExt3.Click += new System.EventHandler(this.buttonExt3_ClickAsync);
            // 
            // buttonExt2
            // 
            this.buttonExt2.Animation.Options.AllTransformTime = 250D;
            this.buttonExt2.Animation.Options.Data = null;
            this.buttonExt2.Animation.ZoomValue = 4;
            this.buttonExt2.BackColor = System.Drawing.Color.LightCoral;
            this.buttonExt2.FlatAppearance.BorderSize = 0;
            this.buttonExt2.Location = new System.Drawing.Point(210, 226);
            this.buttonExt2.Name = "buttonExt2";
            this.buttonExt2.Size = new System.Drawing.Size(100, 32);
            this.buttonExt2.TabIndex = 44;
            this.buttonExt2.Text = "全平多单";
            this.buttonExt2.Click += new System.EventHandler(this.buttonExt2_Click_1);
            // 
            // buttonExt7
            // 
            this.buttonExt7.Animation.Options.AllTransformTime = 250D;
            this.buttonExt7.Animation.Options.Data = null;
            this.buttonExt7.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt7.FlatAppearance.BorderSize = 0;
            this.buttonExt7.Location = new System.Drawing.Point(359, 938);
            this.buttonExt7.Name = "buttonExt7";
            this.buttonExt7.Size = new System.Drawing.Size(100, 32);
            this.buttonExt7.TabIndex = 38;
            this.buttonExt7.Text = "平仓面板";
            this.buttonExt7.UseVisualStyleBackColor = true;
            this.buttonExt7.Click += new System.EventHandler(this.buttonExt7_Click);
            // 
            // btnIndicator
            // 
            this.btnIndicator.Animation.Options.AllTransformTime = 250D;
            this.btnIndicator.Animation.Options.Data = null;
            this.btnIndicator.Animation.ZoomValue = 4;
            this.btnIndicator.BackColor = System.Drawing.Color.DarkGray;
            this.btnIndicator.FlatAppearance.BorderSize = 0;
            this.btnIndicator.Location = new System.Drawing.Point(219, 875);
            this.btnIndicator.Name = "btnIndicator";
            this.btnIndicator.Size = new System.Drawing.Size(100, 32);
            this.btnIndicator.TabIndex = 34;
            this.btnIndicator.Text = "指标统计";
            this.btnIndicator.Click += new System.EventHandler(this.btnIndicator_Click);
            // 
            // buttonExt1
            // 
            this.buttonExt1.Animation.Options.AllTransformTime = 250D;
            this.buttonExt1.Animation.Options.Data = null;
            this.buttonExt1.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt1.FlatAppearance.BorderSize = 0;
            this.buttonExt1.Location = new System.Drawing.Point(224, 938);
            this.buttonExt1.Name = "buttonExt1";
            this.buttonExt1.Size = new System.Drawing.Size(100, 32);
            this.buttonExt1.TabIndex = 33;
            this.buttonExt1.Text = "加载设置";
            this.buttonExt1.UseVisualStyleBackColor = true;
            this.buttonExt1.Click += new System.EventHandler(this.buttonExt1_Click_1);
            // 
            // btnSaveConfig
            // 
            this.btnSaveConfig.Animation.Options.AllTransformTime = 250D;
            this.btnSaveConfig.Animation.Options.Data = null;
            this.btnSaveConfig.BackColor = System.Drawing.Color.OliveDrab;
            this.btnSaveConfig.FlatAppearance.BorderSize = 0;
            this.btnSaveConfig.Location = new System.Drawing.Point(85, 938);
            this.btnSaveConfig.Name = "btnSaveConfig";
            this.btnSaveConfig.Size = new System.Drawing.Size(110, 32);
            this.btnSaveConfig.TabIndex = 32;
            this.btnSaveConfig.Text = "保存设置";
            this.btnSaveConfig.UseVisualStyleBackColor = true;
            this.btnSaveConfig.Click += new System.EventHandler(this.btnSaveConfig_Click);
            // 
            // btnPositionSet
            // 
            this.btnPositionSet.Animation.Options.AllTransformTime = 250D;
            this.btnPositionSet.Animation.Options.Data = null;
            this.btnPositionSet.Animation.ZoomValue = 4;
            this.btnPositionSet.BackColor = System.Drawing.Color.LightCoral;
            this.btnPositionSet.FlatAppearance.BorderSize = 0;
            this.btnPositionSet.Location = new System.Drawing.Point(85, 875);
            this.btnPositionSet.Name = "btnPositionSet";
            this.btnPositionSet.Size = new System.Drawing.Size(100, 32);
            this.btnPositionSet.TabIndex = 31;
            this.btnPositionSet.Text = "默认仓位设置";
            this.btnPositionSet.Click += new System.EventHandler(this.buttonExt1_Click);
            // 
            // btnOpenCondition
            // 
            this.btnOpenCondition.Animation.Options.AllTransformTime = 250D;
            this.btnOpenCondition.Animation.Options.Data = null;
            this.btnOpenCondition.Animation.ZoomValue = 4;
            this.btnOpenCondition.BackColor = System.Drawing.Color.LightCoral;
            this.btnOpenCondition.FlatAppearance.BorderSize = 0;
            this.btnOpenCondition.Location = new System.Drawing.Point(50, 226);
            this.btnOpenCondition.Name = "btnOpenCondition";
            this.btnOpenCondition.Size = new System.Drawing.Size(100, 32);
            this.btnOpenCondition.TabIndex = 30;
            this.btnOpenCondition.Text = "添加策略";
            this.btnOpenCondition.Click += new System.EventHandler(this.buttonExt8_Click);
            // 
            // mStrategyData
            // 
            this.mStrategyData.BackColor = System.Drawing.Color.White;
            this.mStrategyData.Columns = null;
            this.mStrategyData.DataSource = null;
            this.mStrategyData.HeadFont = new System.Drawing.Font("微软雅黑", 12F);
            this.mStrategyData.HeadHeight = 40;
            this.mStrategyData.HeadPadingLeft = 0;
            this.mStrategyData.HeadTextColor = System.Drawing.Color.Black;
            this.mStrategyData.IsShowCheckBox = false;
            this.mStrategyData.IsShowHead = true;
            this.mStrategyData.Location = new System.Drawing.Point(50, 312);
            this.mStrategyData.Name = "mStrategyData";
            this.mStrategyData.Padding = new System.Windows.Forms.Padding(0, 40, 0, 0);
            this.mStrategyData.RowHeight = 40;
            this.mStrategyData.RowType = typeof(HZH_Controls.Controls.UCDataGridViewRow);
            this.mStrategyData.Size = new System.Drawing.Size(1050, 482);
            this.mStrategyData.TabIndex = 56;
            // 
            // buttonExt6
            // 
            this.buttonExt6.Animation.Options.AllTransformTime = 250D;
            this.buttonExt6.Animation.Options.Data = null;
            this.buttonExt6.Animation.ZoomValue = 4;
            this.buttonExt6.BackColor = System.Drawing.Color.LightCoral;
            this.buttonExt6.FlatAppearance.BorderSize = 0;
            this.buttonExt6.Location = new System.Drawing.Point(509, 875);
            this.buttonExt6.Name = "buttonExt6";
            this.buttonExt6.Size = new System.Drawing.Size(100, 32);
            this.buttonExt6.TabIndex = 57;
            this.buttonExt6.Text = "默认加仓设置";
            this.buttonExt6.Click += new System.EventHandler(this.buttonExt6_Click_2);
            // 
            // AutoDialog
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1158, 1023);
            this.Controls.Add(this.buttonExt6);
            this.Controls.Add(this.mStrategyData);
            this.Controls.Add(this.btnSell);
            this.Controls.Add(this.btnBuy);
            this.Controls.Add(this.lblSymbol);
            this.Controls.Add(this.buttonExt5);
            this.Controls.Add(this.buttonExt4);
            this.Controls.Add(this.buttonExt3);
            this.Controls.Add(this.buttonExt2);
            this.Controls.Add(this.txtBalance);
            this.Controls.Add(this.label6);
            this.Controls.Add(this.txtProfit);
            this.Controls.Add(this.label4);
            this.Controls.Add(this.buttonExt7);
            this.Controls.Add(this.BidLabel);
            this.Controls.Add(this.AskLabel);
            this.Controls.Add(this.btnIndicator);
            this.Controls.Add(this.buttonExt1);
            this.Controls.Add(this.btnSaveConfig);
            this.Controls.Add(this.btnPositionSet);
            this.Controls.Add(this.btnOpenCondition);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "AutoDialog";
            this.Text = "自动面板";
            this.Load += new System.EventHandler(this.AutoDialog_Load);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion
        private WinformControlLibraryExtension.ButtonExt btnOpenCondition;
        private WinformControlLibraryExtension.ButtonExt btnPositionSet;
        private WinformControlLibraryExtension.ButtonExt btnSaveConfig;
        private WinformControlLibraryExtension.ButtonExt buttonExt1;
        private WinformControlLibraryExtension.ButtonExt btnIndicator;
        private System.Windows.Forms.Label BidLabel;
        private System.Windows.Forms.Label AskLabel;
        private WinformControlLibraryExtension.ButtonExt buttonExt7;
        private WinformControlLibraryExtension.ButtonExt buttonExt4;
        private WinformControlLibraryExtension.ButtonExt buttonExt3;
        private WinformControlLibraryExtension.ButtonExt buttonExt2;
        private System.Windows.Forms.Label txtBalance;
        private System.Windows.Forms.Label label6;
        private System.Windows.Forms.Label txtProfit;
        private System.Windows.Forms.Label label4;
        private WinformControlLibraryExtension.ButtonExt buttonExt5;
        private System.Windows.Forms.Label lblSymbol;
        private HZH_Controls.Controls.UCBtnExt btnBuy;
        private HZH_Controls.Controls.UCBtnExt btnSell;
        private HZH_Controls.Controls.UCDataGridView mStrategyData;
        private WinformControlLibraryExtension.ButtonExt buttonExt6;
    }
}