namespace PercentHedgeApp
{
    partial class MainForm
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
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
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            label1 = new Label();
            label2 = new Label();
            lblMain = new Label();
            lblSlave = new Label();
            label4 = new Label();
            lblMainAsk = new Label();
            lblMainBid = new Label();
            label6 = new Label();
            lblSlaveBid = new Label();
            label5 = new Label();
            lblSlaveAsk = new Label();
            label8 = new Label();
            button1 = new Button();
            button2 = new Button();
            button3 = new Button();
            label3 = new Label();
            lblAskDiff = new Label();
            lblBidDiff = new Label();
            label10 = new Label();
            lblMaxDiff = new Label();
            label9 = new Label();
            lblMinDiff = new Label();
            label14 = new Label();
            SuspendLayout();
            // 
            // label1
            // 
            label1.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            label1.Location = new Point(94, 19);
            label1.Name = "label1";
            label1.Size = new Size(96, 33);
            label1.TabIndex = 0;
            label1.Text = "当前品种:";
            // 
            // label2
            // 
            label2.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            label2.Location = new Point(399, 19);
            label2.Name = "label2";
            label2.Size = new Size(69, 23);
            label2.TabIndex = 1;
            label2.Text = "从品种:";
            // 
            // lblMain
            // 
            lblMain.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            lblMain.Location = new Point(196, 19);
            lblMain.Name = "lblMain";
            lblMain.Size = new Size(96, 33);
            lblMain.TabIndex = 3;
            lblMain.Text = "当前品种:";
            // 
            // lblSlave
            // 
            lblSlave.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            lblSlave.Location = new Point(490, 19);
            lblSlave.Name = "lblSlave";
            lblSlave.Size = new Size(96, 33);
            lblSlave.TabIndex = 4;
            lblSlave.Text = "当前品种:";
            // 
            // label4
            // 
            label4.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            label4.Location = new Point(94, 71);
            label4.Name = "label4";
            label4.Size = new Size(71, 28);
            label4.TabIndex = 6;
            label4.Text = "Ask:";
            // 
            // lblMainAsk
            // 
            lblMainAsk.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            lblMainAsk.Location = new Point(207, 71);
            lblMainAsk.Name = "lblMainAsk";
            lblMainAsk.Size = new Size(107, 28);
            lblMainAsk.TabIndex = 7;
            lblMainAsk.Text = "Ask:";
            // 
            // lblMainBid
            // 
            lblMainBid.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            lblMainBid.Location = new Point(207, 122);
            lblMainBid.Name = "lblMainBid";
            lblMainBid.Size = new Size(113, 28);
            lblMainBid.TabIndex = 11;
            lblMainBid.Text = "Ask:";
            // 
            // label6
            // 
            label6.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            label6.Location = new Point(94, 122);
            label6.Name = "label6";
            label6.Size = new Size(71, 28);
            label6.TabIndex = 10;
            label6.Text = "Bid:";
            // 
            // lblSlaveBid
            // 
            lblSlaveBid.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            lblSlaveBid.Location = new Point(524, 122);
            lblSlaveBid.Name = "lblSlaveBid";
            lblSlaveBid.Size = new Size(140, 28);
            lblSlaveBid.TabIndex = 15;
            lblSlaveBid.Text = "Ask:";
            // 
            // label5
            // 
            label5.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            label5.Location = new Point(411, 122);
            label5.Name = "label5";
            label5.Size = new Size(71, 28);
            label5.TabIndex = 14;
            label5.Text = "Bid:";
            // 
            // lblSlaveAsk
            // 
            lblSlaveAsk.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            lblSlaveAsk.Location = new Point(524, 71);
            lblSlaveAsk.Name = "lblSlaveAsk";
            lblSlaveAsk.Size = new Size(128, 28);
            lblSlaveAsk.TabIndex = 13;
            lblSlaveAsk.Text = "Ask:";
            // 
            // label8
            // 
            label8.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            label8.Location = new Point(411, 71);
            label8.Name = "label8";
            label8.Size = new Size(71, 28);
            label8.TabIndex = 12;
            label8.Text = "Ask:";
            // 
            // button1
            // 
            button1.Location = new Point(81, 312);
            button1.Name = "button1";
            button1.Size = new Size(84, 44);
            button1.TabIndex = 16;
            button1.Text = "平仓设置";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // button2
            // 
            button2.Location = new Point(232, 312);
            button2.Name = "button2";
            button2.Size = new Size(84, 44);
            button2.TabIndex = 17;
            button2.Text = "平主多从空";
            button2.UseVisualStyleBackColor = true;
            button2.Click += button2_Click;
            // 
            // button3
            // 
            button3.Location = new Point(386, 312);
            button3.Name = "button3";
            button3.Size = new Size(84, 44);
            button3.TabIndex = 18;
            button3.Text = "平主空从多";
            button3.UseVisualStyleBackColor = true;
            button3.Click += button3_Click;
            // 
            // label3
            // 
            label3.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            label3.Location = new Point(640, 72);
            label3.Name = "label3";
            label3.Size = new Size(84, 28);
            label3.TabIndex = 19;
            label3.Text = "Ask差值:";
            // 
            // lblAskDiff
            // 
            lblAskDiff.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            lblAskDiff.Location = new Point(784, 72);
            lblAskDiff.Name = "lblAskDiff";
            lblAskDiff.Size = new Size(84, 28);
            lblAskDiff.TabIndex = 20;
            lblAskDiff.Text = "Ask差值:";
            // 
            // lblBidDiff
            // 
            lblBidDiff.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            lblBidDiff.Location = new Point(784, 122);
            lblBidDiff.Name = "lblBidDiff";
            lblBidDiff.Size = new Size(84, 28);
            lblBidDiff.TabIndex = 22;
            lblBidDiff.Text = "Ask差值:";
            // 
            // label10
            // 
            label10.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            label10.Location = new Point(640, 122);
            label10.Name = "label10";
            label10.Size = new Size(84, 28);
            label10.TabIndex = 21;
            label10.Text = "Bid差值:";
            // 
            // lblMaxDiff
            // 
            lblMaxDiff.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            lblMaxDiff.Location = new Point(223, 186);
            lblMaxDiff.Name = "lblMaxDiff";
            lblMaxDiff.Size = new Size(113, 28);
            lblMaxDiff.TabIndex = 24;
            lblMaxDiff.Text = "Ask:";
            // 
            // label9
            // 
            label9.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            label9.Location = new Point(94, 186);
            label9.Name = "label9";
            label9.Size = new Size(96, 28);
            label9.TabIndex = 23;
            label9.Text = "最大差值:";
            // 
            // lblMinDiff
            // 
            lblMinDiff.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            lblMinDiff.Location = new Point(539, 186);
            lblMinDiff.Name = "lblMinDiff";
            lblMinDiff.Size = new Size(113, 28);
            lblMinDiff.TabIndex = 28;
            lblMinDiff.Text = "Ask:";
            // 
            // label14
            // 
            label14.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Point);
            label14.Location = new Point(411, 186);
            label14.Name = "label14";
            label14.Size = new Size(71, 28);
            label14.TabIndex = 27;
            label14.Text = "最小差值:";
            // 
            // MainForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(880, 510);
            Controls.Add(lblMinDiff);
            Controls.Add(label14);
            Controls.Add(lblMaxDiff);
            Controls.Add(label9);
            Controls.Add(lblBidDiff);
            Controls.Add(label10);
            Controls.Add(lblAskDiff);
            Controls.Add(label3);
            Controls.Add(button3);
            Controls.Add(button2);
            Controls.Add(button1);
            Controls.Add(lblSlaveBid);
            Controls.Add(label5);
            Controls.Add(lblSlaveAsk);
            Controls.Add(label8);
            Controls.Add(lblMainBid);
            Controls.Add(label6);
            Controls.Add(lblMainAsk);
            Controls.Add(label4);
            Controls.Add(lblSlave);
            Controls.Add(lblMain);
            Controls.Add(label2);
            Controls.Add(label1);
            Name = "MainForm";
            Text = "Form1";
            Load += MainForm_Load;
            ResumeLayout(false);
        }

        #endregion

        private Label label1;
        private Label label2;
        private Label lblMain;
        private Label lblSlave;
        private Label label4;
        private Label lblMainAsk;
        private Label lblMainBid;
        private Label label6;
        private Label lblSlaveBid;
        private Label label5;
        private Label lblSlaveAsk;
        private Label label8;
        private Button button1;
        private Button button2;
        private Button button3;
        private Label label3;
        private Label lblAskDiff;
        private Label lblBidDiff;
        private Label label10;
        private Label lblMaxDiff;
        private Label label9;
        private Label lblMinDiff;
        private Label label14;
    }
}
