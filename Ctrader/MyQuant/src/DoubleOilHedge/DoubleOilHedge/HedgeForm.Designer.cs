namespace DoubleOilHedge {
    partial class HedgeForm {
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
            groupBox1 = new GroupBox();
            lblSellRate = new Label();
            txtSellRate = new TextBox();
            label8 = new Label();
            txtBuyRate = new TextBox();
            lblProfit = new Label();
            lblAccount = new Label();
            label6 = new Label();
            label5 = new Label();
            BidDifference = new Label();
            AskDifference = new Label();
            label3 = new Label();
            label2 = new Label();
            lblSlaveBid = new Label();
            lblSlaveAsk = new Label();
            lblMainBid = new Label();
            lblMainAsk = new Label();
            lblSlaveSymbol = new Label();
            label4 = new Label();
            lblMainSymbol = new Label();
            label1 = new Label();
            groupBox2 = new GroupBox();
            button4 = new Button();
            button3 = new Button();
            button2 = new Button();
            button1 = new Button();
            groupBox3 = new GroupBox();
            button7 = new Button();
            button6 = new Button();
            button5 = new Button();
            label7 = new Label();
            txtManualLot = new TextBox();
            groupBox1.SuspendLayout();
            groupBox2.SuspendLayout();
            groupBox3.SuspendLayout();
            SuspendLayout();
            // 
            // groupBox1
            // 
            groupBox1.Controls.Add(lblSellRate);
            groupBox1.Controls.Add(txtSellRate);
            groupBox1.Controls.Add(label8);
            groupBox1.Controls.Add(txtBuyRate);
            groupBox1.Controls.Add(lblProfit);
            groupBox1.Controls.Add(lblAccount);
            groupBox1.Controls.Add(label6);
            groupBox1.Controls.Add(label5);
            groupBox1.Controls.Add(BidDifference);
            groupBox1.Controls.Add(AskDifference);
            groupBox1.Controls.Add(label3);
            groupBox1.Controls.Add(label2);
            groupBox1.Controls.Add(lblSlaveBid);
            groupBox1.Controls.Add(lblSlaveAsk);
            groupBox1.Controls.Add(lblMainBid);
            groupBox1.Controls.Add(lblMainAsk);
            groupBox1.Controls.Add(lblSlaveSymbol);
            groupBox1.Controls.Add(label4);
            groupBox1.Controls.Add(lblMainSymbol);
            groupBox1.Controls.Add(label1);
            groupBox1.Location = new Point(81, 31);
            groupBox1.Name = "groupBox1";
            groupBox1.Size = new Size(1015, 328);
            groupBox1.TabIndex = 0;
            groupBox1.TabStop = false;
            groupBox1.Text = "品种";
            // 
            // lblSellRate
            // 
            lblSellRate.Font = new Font("Microsoft YaHei UI", 15.75F, FontStyle.Regular, GraphicsUnit.Point);
            lblSellRate.Location = new Point(431, 225);
            lblSellRate.Name = "lblSellRate";
            lblSellRate.Size = new Size(221, 34);
            lblSellRate.TabIndex = 18;
            lblSellRate.Text = "主品种做空倍数:";
            // 
            // txtSellRate
            // 
            txtSellRate.Location = new Point(658, 225);
            txtSellRate.Name = "txtSellRate";
            txtSellRate.Size = new Size(100, 23);
            txtSellRate.TabIndex = 19;
            // 
            // label8
            // 
            label8.Font = new Font("Microsoft YaHei UI", 15.75F, FontStyle.Regular, GraphicsUnit.Point);
            label8.Location = new Point(45, 225);
            label8.Name = "label8";
            label8.Size = new Size(181, 34);
            label8.TabIndex = 6;
            label8.Text = "主品种做多倍数:";
            // 
            // txtBuyRate
            // 
            txtBuyRate.Location = new Point(252, 231);
            txtBuyRate.Name = "txtBuyRate";
            txtBuyRate.Size = new Size(100, 23);
            txtBuyRate.TabIndex = 17;
            // 
            // lblProfit
            // 
            lblProfit.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            lblProfit.Location = new Point(729, 94);
            lblProfit.Name = "lblProfit";
            lblProfit.Size = new Size(110, 46);
            lblProfit.TabIndex = 16;
            lblProfit.Text = "总金额";
            // 
            // lblAccount
            // 
            lblAccount.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            lblAccount.Location = new Point(729, 28);
            lblAccount.Name = "lblAccount";
            lblAccount.Size = new Size(110, 46);
            lblAccount.TabIndex = 15;
            lblAccount.Text = "总金额";
            // 
            // label6
            // 
            label6.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            label6.Location = new Point(597, 94);
            label6.Name = "label6";
            label6.Size = new Size(76, 52);
            label6.TabIndex = 14;
            label6.Text = "盈利:";
            // 
            // label5
            // 
            label5.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            label5.Location = new Point(597, 28);
            label5.Name = "label5";
            label5.Size = new Size(110, 46);
            label5.TabIndex = 13;
            label5.Text = "总金额";
            // 
            // BidDifference
            // 
            BidDifference.Location = new Point(487, 168);
            BidDifference.Name = "BidDifference";
            BidDifference.Size = new Size(186, 32);
            BidDifference.TabIndex = 12;
            BidDifference.Text = "Bid差值";
            // 
            // AskDifference
            // 
            AskDifference.Location = new Point(173, 168);
            AskDifference.Name = "AskDifference";
            AskDifference.Size = new Size(136, 47);
            AskDifference.TabIndex = 11;
            AskDifference.Text = "Ask差值";
            // 
            // label3
            // 
            label3.Location = new Point(368, 168);
            label3.Name = "label3";
            label3.Size = new Size(96, 23);
            label3.TabIndex = 10;
            label3.Text = "Bid差值:";
            // 
            // label2
            // 
            label2.Location = new Point(54, 168);
            label2.Name = "label2";
            label2.Size = new Size(96, 23);
            label2.TabIndex = 9;
            label2.Text = "Ask差值:";
            // 
            // lblSlaveBid
            // 
            lblSlaveBid.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            lblSlaveBid.Location = new Point(487, 94);
            lblSlaveBid.Name = "lblSlaveBid";
            lblSlaveBid.Size = new Size(85, 38);
            lblSlaveBid.TabIndex = 8;
            lblSlaveBid.Text = "label3";
            // 
            // lblSlaveAsk
            // 
            lblSlaveAsk.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            lblSlaveAsk.Location = new Point(368, 94);
            lblSlaveAsk.Name = "lblSlaveAsk";
            lblSlaveAsk.Size = new Size(96, 38);
            lblSlaveAsk.TabIndex = 7;
            lblSlaveAsk.Text = "label2";
            // 
            // lblMainBid
            // 
            lblMainBid.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            lblMainBid.Location = new Point(173, 94);
            lblMainBid.Name = "lblMainBid";
            lblMainBid.Size = new Size(85, 38);
            lblMainBid.TabIndex = 6;
            lblMainBid.Text = "label3";
            // 
            // lblMainAsk
            // 
            lblMainAsk.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            lblMainAsk.Location = new Point(54, 94);
            lblMainAsk.Name = "lblMainAsk";
            lblMainAsk.Size = new Size(96, 38);
            lblMainAsk.TabIndex = 5;
            lblMainAsk.Text = "label2";
            // 
            // lblSlaveSymbol
            // 
            lblSlaveSymbol.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            lblSlaveSymbol.Location = new Point(462, 28);
            lblSlaveSymbol.Name = "lblSlaveSymbol";
            lblSlaveSymbol.Size = new Size(110, 46);
            lblSlaveSymbol.TabIndex = 4;
            lblSlaveSymbol.Text = "从品种";
            // 
            // label4
            // 
            label4.Font = new Font("Microsoft YaHei UI", 20F, FontStyle.Regular, GraphicsUnit.Point);
            label4.Location = new Point(358, 28);
            label4.Name = "label4";
            label4.Size = new Size(123, 46);
            label4.TabIndex = 3;
            label4.Text = "从品种:";
            // 
            // lblMainSymbol
            // 
            lblMainSymbol.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            lblMainSymbol.Location = new Point(153, 28);
            lblMainSymbol.Name = "lblMainSymbol";
            lblMainSymbol.Size = new Size(199, 46);
            lblMainSymbol.TabIndex = 1;
            lblMainSymbol.Text = "主品种";
            // 
            // label1
            // 
            label1.Font = new Font("Microsoft YaHei UI", 20F, FontStyle.Regular, GraphicsUnit.Point);
            label1.Location = new Point(45, 28);
            label1.Name = "label1";
            label1.Size = new Size(123, 46);
            label1.TabIndex = 0;
            label1.Text = "主品种：";
            // 
            // groupBox2
            // 
            groupBox2.Controls.Add(button4);
            groupBox2.Controls.Add(button3);
            groupBox2.Controls.Add(button2);
            groupBox2.Controls.Add(button1);
            groupBox2.Location = new Point(81, 365);
            groupBox2.Name = "groupBox2";
            groupBox2.Size = new Size(1015, 152);
            groupBox2.TabIndex = 1;
            groupBox2.TabStop = false;
            groupBox2.Text = "统计面板";
            // 
            // button4
            // 
            button4.Location = new Point(368, 51);
            button4.Name = "button4";
            button4.Size = new Size(114, 41);
            button4.TabIndex = 3;
            button4.Text = "顺势加仓面板";
            button4.UseVisualStyleBackColor = true;
            // 
            // button3
            // 
            button3.Location = new Point(534, 51);
            button3.Name = "button3";
            button3.Size = new Size(96, 41);
            button3.TabIndex = 2;
            button3.Text = "平仓面板";
            button3.UseVisualStyleBackColor = true;
            button3.Click += button3_Click;
            // 
            // button2
            // 
            button2.Location = new Point(208, 51);
            button2.Name = "button2";
            button2.Size = new Size(114, 41);
            button2.TabIndex = 1;
            button2.Text = "逆势加仓面板";
            button2.UseVisualStyleBackColor = true;
            button2.Click += button2_Click;
            // 
            // button1
            // 
            button1.Location = new Point(63, 51);
            button1.Name = "button1";
            button1.Size = new Size(96, 41);
            button1.TabIndex = 0;
            button1.Text = "开仓面板";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // groupBox3
            // 
            groupBox3.Controls.Add(button7);
            groupBox3.Controls.Add(button6);
            groupBox3.Controls.Add(button5);
            groupBox3.Controls.Add(label7);
            groupBox3.Controls.Add(txtManualLot);
            groupBox3.Location = new Point(81, 523);
            groupBox3.Name = "groupBox3";
            groupBox3.Size = new Size(884, 160);
            groupBox3.TabIndex = 4;
            groupBox3.TabStop = false;
            groupBox3.Text = "手工单";
            // 
            // button7
            // 
            button7.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            button7.Location = new Point(406, 95);
            button7.Name = "button7";
            button7.Size = new Size(101, 42);
            button7.TabIndex = 8;
            button7.Text = "全部平仓";
            button7.UseVisualStyleBackColor = true;
            button7.Click += button7_Click;
            // 
            // button6
            // 
            button6.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            button6.Location = new Point(232, 95);
            button6.Name = "button6";
            button6.Size = new Size(103, 42);
            button6.TabIndex = 7;
            button6.Text = "做空";
            button6.UseVisualStyleBackColor = true;
            button6.Click += button6_Click;
            // 
            // button5
            // 
            button5.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            button5.Location = new Point(47, 95);
            button5.Name = "button5";
            button5.Size = new Size(121, 42);
            button5.TabIndex = 6;
            button5.Text = "做多";
            button5.UseVisualStyleBackColor = true;
            button5.Click += button5_Click;
            // 
            // label7
            // 
            label7.Font = new Font("Microsoft YaHei UI", 15.75F, FontStyle.Regular, GraphicsUnit.Point);
            label7.Location = new Point(38, 25);
            label7.Name = "label7";
            label7.Size = new Size(143, 34);
            label7.TabIndex = 5;
            label7.Text = "主品种手数:";
            // 
            // txtManualLot
            // 
            txtManualLot.Location = new Point(207, 31);
            txtManualLot.Name = "txtManualLot";
            txtManualLot.Size = new Size(100, 23);
            txtManualLot.TabIndex = 4;
            // 
            // HedgeForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1123, 713);
            Controls.Add(groupBox3);
            Controls.Add(groupBox2);
            Controls.Add(groupBox1);
            Name = "HedgeForm";
            Text = "对冲面板";
            Load += Form1_Load;
            groupBox1.ResumeLayout(false);
            groupBox1.PerformLayout();
            groupBox2.ResumeLayout(false);
            groupBox3.ResumeLayout(false);
            groupBox3.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private GroupBox groupBox1;
        private Label label1;
        private Label lblMainSymbol;
        private Label label4;
        private Label lblSlaveSymbol;
        private GroupBox groupBox2;
        private Button button1;
        private Button button3;
        private Button button2;
        private Label lblMainBid;
        private Label lblMainAsk;
        private Label lblSlaveBid;
        private Label lblSlaveAsk;
        private Label label2;
        private Label label3;
        private Label BidDifference;
        private Label AskDifference;
        private UI.hml.控件.ButtonExt buttonExt1;
        private UI.hml.控件.ButtonExt buttonExt2;
        private Label label6;
        private Label label5;
        private Label lblProfit;
        private Label lblAccount;
        private UI.hml.控件.ButtonExt buttonExt3;
        private UI.hml.控件.ButtonExt buttonExt4;
        private GroupBox groupBox3;
        private Label label7;
        private TextBox txtManualLot;
        private Label lblSellRate;
        private TextBox txtSellRate;
        private Label label8;
        private TextBox txtBuyRate;
        private UI.hml.控件.ButtonExt BtnCloseAll;
        private UI.hml.控件.ButtonExt buttonExt5;
        private Button button4;
        private Button button7;
        private Button button6;
        private Button button5;
    }
}