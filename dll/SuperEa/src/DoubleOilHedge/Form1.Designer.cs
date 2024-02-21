namespace DoubleOilHedge
{
    partial class Form1
    {
        /// <summary>
        /// 必需的设计器变量。
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows 窗体设计器生成的代码

        /// <summary>
        /// 设计器支持所需的方法 - 不要修改
        /// 使用代码编辑器修改此方法的内容。
        /// </summary>
        private void InitializeComponent()
        {
            this.buttonExt1 = new WinformControlLibraryExtension.ButtonExt();
            this.buttonExt2 = new WinformControlLibraryExtension.ButtonExt();
            this.buttonExt3 = new WinformControlLibraryExtension.ButtonExt();
            this.lblmainSymbol = new System.Windows.Forms.Label();
            this.mainSymbol = new System.Windows.Forms.Label();
            this.label3 = new System.Windows.Forms.Label();
            this.slaveSymbol = new System.Windows.Forms.Label();
            this.buttonExt4 = new WinformControlLibraryExtension.ButtonExt();
            this.buttonExt5 = new WinformControlLibraryExtension.ButtonExt();
            this.buttonExt6 = new WinformControlLibraryExtension.ButtonExt();
            this.buttonExt7 = new WinformControlLibraryExtension.ButtonExt();
            this.lblMainAskPrice = new System.Windows.Forms.Label();
            this.lblMainBidPrice = new System.Windows.Forms.Label();
            this.lblSlaveBidPrice = new System.Windows.Forms.Label();
            this.lblSlaveAskPrice = new System.Windows.Forms.Label();
            this.buttonExt8 = new WinformControlLibraryExtension.ButtonExt();
            this.SuspendLayout();
            // 
            // buttonExt1
            // 
            this.buttonExt1.Animation.Options.AllTransformTime = 250D;
            this.buttonExt1.Animation.Options.Data = null;
            this.buttonExt1.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt1.FlatAppearance.BorderSize = 0;
            this.buttonExt1.Location = new System.Drawing.Point(32, 428);
            this.buttonExt1.Name = "buttonExt1";
            this.buttonExt1.Size = new System.Drawing.Size(100, 40);
            this.buttonExt1.TabIndex = 0;
            this.buttonExt1.Text = "多单开关";
            this.buttonExt1.UseVisualStyleBackColor = true;
            this.buttonExt1.Click += new System.EventHandler(this.buttonExt1_Click);
            // 
            // buttonExt2
            // 
            this.buttonExt2.Animation.Options.AllTransformTime = 250D;
            this.buttonExt2.Animation.Options.Data = null;
            this.buttonExt2.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt2.FlatAppearance.BorderSize = 0;
            this.buttonExt2.Location = new System.Drawing.Point(180, 428);
            this.buttonExt2.Name = "buttonExt2";
            this.buttonExt2.Size = new System.Drawing.Size(100, 40);
            this.buttonExt2.TabIndex = 1;
            this.buttonExt2.Text = "空单开关";
            this.buttonExt2.UseVisualStyleBackColor = true;
            this.buttonExt2.Click += new System.EventHandler(this.buttonExt2_Click);
            // 
            // buttonExt3
            // 
            this.buttonExt3.Animation.Options.AllTransformTime = 250D;
            this.buttonExt3.Animation.Options.Data = null;
            this.buttonExt3.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt3.FlatAppearance.BorderSize = 0;
            this.buttonExt3.Location = new System.Drawing.Point(32, 530);
            this.buttonExt3.Name = "buttonExt3";
            this.buttonExt3.Size = new System.Drawing.Size(100, 40);
            this.buttonExt3.TabIndex = 2;
            this.buttonExt3.Text = "开仓条件";
            this.buttonExt3.UseVisualStyleBackColor = true;
            this.buttonExt3.Click += new System.EventHandler(this.buttonExt3_Click);
            // 
            // lblmainSymbol
            // 
            this.lblmainSymbol.Font = new System.Drawing.Font("宋体", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.lblmainSymbol.Location = new System.Drawing.Point(54, 37);
            this.lblmainSymbol.Name = "lblmainSymbol";
            this.lblmainSymbol.Size = new System.Drawing.Size(78, 32);
            this.lblmainSymbol.TabIndex = 3;
            this.lblmainSymbol.Text = "主品种:";
            // 
            // mainSymbol
            // 
            this.mainSymbol.Font = new System.Drawing.Font("宋体", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.mainSymbol.Location = new System.Drawing.Point(177, 37);
            this.mainSymbol.Name = "mainSymbol";
            this.mainSymbol.Size = new System.Drawing.Size(78, 32);
            this.mainSymbol.TabIndex = 4;
            this.mainSymbol.Text = "主品种:";
            // 
            // label3
            // 
            this.label3.Font = new System.Drawing.Font("宋体", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.label3.Location = new System.Drawing.Point(323, 37);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(78, 32);
            this.label3.TabIndex = 5;
            this.label3.Text = "从品种:";
            // 
            // slaveSymbol
            // 
            this.slaveSymbol.Font = new System.Drawing.Font("宋体", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.slaveSymbol.Location = new System.Drawing.Point(449, 37);
            this.slaveSymbol.Name = "slaveSymbol";
            this.slaveSymbol.Size = new System.Drawing.Size(78, 32);
            this.slaveSymbol.TabIndex = 6;
            this.slaveSymbol.Text = "从品种:";
            // 
            // buttonExt4
            // 
            this.buttonExt4.Animation.Options.AllTransformTime = 250D;
            this.buttonExt4.Animation.Options.Data = null;
            this.buttonExt4.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt4.FlatAppearance.BorderSize = 0;
            this.buttonExt4.Location = new System.Drawing.Point(32, 316);
            this.buttonExt4.Name = "buttonExt4";
            this.buttonExt4.Size = new System.Drawing.Size(100, 40);
            this.buttonExt4.TabIndex = 7;
            this.buttonExt4.Text = "多单开关";
            this.buttonExt4.UseVisualStyleBackColor = true;
            this.buttonExt4.Click += new System.EventHandler(this.buttonExt4_Click);
            // 
            // buttonExt5
            // 
            this.buttonExt5.Animation.Options.AllTransformTime = 250D;
            this.buttonExt5.Animation.Options.Data = null;
            this.buttonExt5.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt5.FlatAppearance.BorderSize = 0;
            this.buttonExt5.Location = new System.Drawing.Point(180, 316);
            this.buttonExt5.Name = "buttonExt5";
            this.buttonExt5.Size = new System.Drawing.Size(100, 40);
            this.buttonExt5.TabIndex = 8;
            this.buttonExt5.Text = "多单开关";
            this.buttonExt5.UseVisualStyleBackColor = true;
            // 
            // buttonExt6
            // 
            this.buttonExt6.Animation.Options.AllTransformTime = 250D;
            this.buttonExt6.Animation.Options.Data = null;
            this.buttonExt6.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt6.FlatAppearance.BorderSize = 0;
            this.buttonExt6.Location = new System.Drawing.Point(467, 316);
            this.buttonExt6.Name = "buttonExt6";
            this.buttonExt6.Size = new System.Drawing.Size(100, 40);
            this.buttonExt6.TabIndex = 10;
            this.buttonExt6.Text = "多单开关";
            this.buttonExt6.UseVisualStyleBackColor = true;
            // 
            // buttonExt7
            // 
            this.buttonExt7.Animation.Options.AllTransformTime = 250D;
            this.buttonExt7.Animation.Options.Data = null;
            this.buttonExt7.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt7.FlatAppearance.BorderSize = 0;
            this.buttonExt7.Location = new System.Drawing.Point(326, 316);
            this.buttonExt7.Name = "buttonExt7";
            this.buttonExt7.Size = new System.Drawing.Size(100, 40);
            this.buttonExt7.TabIndex = 9;
            this.buttonExt7.Text = "多单开关";
            this.buttonExt7.UseVisualStyleBackColor = true;
            // 
            // lblMainAskPrice
            // 
            this.lblMainAskPrice.Font = new System.Drawing.Font("宋体", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.lblMainAskPrice.Location = new System.Drawing.Point(54, 100);
            this.lblMainAskPrice.Name = "lblMainAskPrice";
            this.lblMainAskPrice.Size = new System.Drawing.Size(78, 32);
            this.lblMainAskPrice.TabIndex = 11;
            this.lblMainAskPrice.Text = "主品种:";
            // 
            // lblMainBidPrice
            // 
            this.lblMainBidPrice.Font = new System.Drawing.Font("宋体", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.lblMainBidPrice.Location = new System.Drawing.Point(177, 100);
            this.lblMainBidPrice.Name = "lblMainBidPrice";
            this.lblMainBidPrice.Size = new System.Drawing.Size(78, 32);
            this.lblMainBidPrice.TabIndex = 12;
            this.lblMainBidPrice.Text = "主品种:";
            // 
            // lblSlaveBidPrice
            // 
            this.lblSlaveBidPrice.Font = new System.Drawing.Font("宋体", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.lblSlaveBidPrice.Location = new System.Drawing.Point(449, 91);
            this.lblSlaveBidPrice.Name = "lblSlaveBidPrice";
            this.lblSlaveBidPrice.Size = new System.Drawing.Size(78, 32);
            this.lblSlaveBidPrice.TabIndex = 14;
            this.lblSlaveBidPrice.Text = "主品种:";
            // 
            // lblSlaveAskPrice
            // 
            this.lblSlaveAskPrice.Font = new System.Drawing.Font("宋体", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.lblSlaveAskPrice.Location = new System.Drawing.Point(326, 100);
            this.lblSlaveAskPrice.Name = "lblSlaveAskPrice";
            this.lblSlaveAskPrice.Size = new System.Drawing.Size(78, 32);
            this.lblSlaveAskPrice.TabIndex = 13;
            this.lblSlaveAskPrice.Text = "主品种:";
            // 
            // buttonExt8
            // 
            this.buttonExt8.Animation.Options.AllTransformTime = 250D;
            this.buttonExt8.Animation.Options.Data = null;
            this.buttonExt8.BackColor = System.Drawing.Color.OliveDrab;
            this.buttonExt8.FlatAppearance.BorderSize = 0;
            this.buttonExt8.Location = new System.Drawing.Point(32, 182);
            this.buttonExt8.Name = "buttonExt8";
            this.buttonExt8.Size = new System.Drawing.Size(100, 40);
            this.buttonExt8.TabIndex = 15;
            this.buttonExt8.Text = "buttonExt8";
            this.buttonExt8.UseVisualStyleBackColor = true;
            // 
            // Form1
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(622, 593);
            this.Controls.Add(this.buttonExt8);
            this.Controls.Add(this.lblSlaveBidPrice);
            this.Controls.Add(this.lblSlaveAskPrice);
            this.Controls.Add(this.lblMainBidPrice);
            this.Controls.Add(this.lblMainAskPrice);
            this.Controls.Add(this.buttonExt6);
            this.Controls.Add(this.buttonExt7);
            this.Controls.Add(this.buttonExt5);
            this.Controls.Add(this.buttonExt4);
            this.Controls.Add(this.slaveSymbol);
            this.Controls.Add(this.label3);
            this.Controls.Add(this.mainSymbol);
            this.Controls.Add(this.lblmainSymbol);
            this.Controls.Add(this.buttonExt3);
            this.Controls.Add(this.buttonExt2);
            this.Controls.Add(this.buttonExt1);
            this.Name = "Form1";
            this.Text = "Form1";
            this.Load += new System.EventHandler(this.Form1_Load);
            this.ResumeLayout(false);

        }

        #endregion

        private WinformControlLibraryExtension.ButtonExt buttonExt1;
        private WinformControlLibraryExtension.ButtonExt buttonExt2;
        private WinformControlLibraryExtension.ButtonExt buttonExt3;
        private System.Windows.Forms.Label lblmainSymbol;
        private System.Windows.Forms.Label mainSymbol;
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.Label slaveSymbol;
        private WinformControlLibraryExtension.ButtonExt buttonExt4;
        private WinformControlLibraryExtension.ButtonExt buttonExt5;
        private WinformControlLibraryExtension.ButtonExt buttonExt6;
        private WinformControlLibraryExtension.ButtonExt buttonExt7;
        private System.Windows.Forms.Label lblMainAskPrice;
        private System.Windows.Forms.Label lblMainBidPrice;
        private System.Windows.Forms.Label lblSlaveBidPrice;
        private System.Windows.Forms.Label lblSlaveAskPrice;
        private WinformControlLibraryExtension.ButtonExt buttonExt8;
    }
}

