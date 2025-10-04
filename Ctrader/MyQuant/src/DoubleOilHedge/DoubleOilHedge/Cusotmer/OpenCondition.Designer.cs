namespace DoubleOilHedge.Cusotmer {
    partial class OpenCondition {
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
            button1 = new Button();
            txtOverSlaveVolme = new HZH_Controls.Controls.TextBoxEx();
            switchOpenMax = new UI.hml.控件.SwitchButtonExt();
            txtOverMasterVolme = new HZH_Controls.Controls.TextBoxEx();
            swithGreaterSlaveTradeType = new UI.hml.控件.SwitchButtonExt();
            label7 = new Label();
            switchGreaterMainTradeType = new UI.hml.控件.SwitchButtonExt();
            label6 = new Label();
            label2 = new Label();
            txtMaxOpenValue = new TextBox();
            label1 = new Label();
            groupBox2 = new GroupBox();
            button2 = new Button();
            txtLessSlaveVolme = new HZH_Controls.Controls.TextBoxEx();
            txtLessMasterVolme = new HZH_Controls.Controls.TextBoxEx();
            label5 = new Label();
            label8 = new Label();
            switchOpenMin = new UI.hml.控件.SwitchButtonExt();
            swtichMinSlaveTradeType = new UI.hml.控件.SwitchButtonExt();
            swtichMinMainTradeType = new UI.hml.控件.SwitchButtonExt();
            label3 = new Label();
            txtMinValue = new TextBox();
            label4 = new Label();
            buttonExt1 = new UI.hml.控件.ButtonExt();
            buttonExt2 = new UI.hml.控件.ButtonExt();
            groupBox1.SuspendLayout();
            groupBox2.SuspendLayout();
            SuspendLayout();
            // 
            // groupBox1
            // 
            groupBox1.Controls.Add(button1);
            groupBox1.Controls.Add(txtOverSlaveVolme);
            groupBox1.Controls.Add(switchOpenMax);
            groupBox1.Controls.Add(txtOverMasterVolme);
            groupBox1.Controls.Add(swithGreaterSlaveTradeType);
            groupBox1.Controls.Add(label7);
            groupBox1.Controls.Add(switchGreaterMainTradeType);
            groupBox1.Controls.Add(label6);
            groupBox1.Controls.Add(label2);
            groupBox1.Controls.Add(txtMaxOpenValue);
            groupBox1.Controls.Add(label1);
            groupBox1.Location = new Point(80, 40);
            groupBox1.Name = "groupBox1";
            groupBox1.Size = new Size(860, 245);
            groupBox1.TabIndex = 0;
            groupBox1.TabStop = false;
            groupBox1.Text = "大于";
            // 
            // button1
            // 
            button1.Location = new Point(37, 174);
            button1.Name = "button1";
            button1.Size = new Size(188, 36);
            button1.TabIndex = 7;
            button1.Text = "加仓面板";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // txtOverSlaveVolme
            // 
            txtOverSlaveVolme.DecLength = 2;
            txtOverSlaveVolme.InputType = HZH_Controls.TextInputType.Number;
            txtOverSlaveVolme.Location = new Point(574, 37);
            txtOverSlaveVolme.MaxValue = new decimal(new int[] { 1000000, 0, 0, 0 });
            txtOverSlaveVolme.MinValue = new decimal(new int[] { 1000000, 0, 0, int.MinValue });
            txtOverSlaveVolme.MyRectangle = new Rectangle(0, 0, 0, 0);
            txtOverSlaveVolme.Name = "txtOverSlaveVolme";
            txtOverSlaveVolme.OldText = null;
            txtOverSlaveVolme.PromptColor = Color.Gray;
            txtOverSlaveVolme.PromptFont = new Font("微软雅黑", 15F, FontStyle.Regular, GraphicsUnit.Pixel);
            txtOverSlaveVolme.PromptText = "";
            txtOverSlaveVolme.RegexPattern = "";
            txtOverSlaveVolme.Size = new Size(127, 23);
            txtOverSlaveVolme.TabIndex = 4;
            txtOverSlaveVolme.TextChanged += textBoxEx2_TextChanged;
            txtOverSlaveVolme.KeyPress += txtMaxOpenValue_KeyPress;
            // 
            // switchOpenMax
            // 
            switchOpenMax.CheckedBackColor = Color.FromArgb(255, 0, 0);
            switchOpenMax.CheckedSlideBackColor = Color.FromArgb(255, 255, 255);
            switchOpenMax.DisableBorderColor = Color.FromArgb(192, 192, 192);
            switchOpenMax.DisableSlideBackColor = Color.FromArgb(255, 255, 255);
            switchOpenMax.DisableSlideBorderColor = Color.FromArgb(255, 255, 255);
            switchOpenMax.DisableTextColor = Color.FromArgb(192, 192, 192);
            switchOpenMax.Font = new Font("宋体", 11F, FontStyle.Bold, GraphicsUnit.Point);
            switchOpenMax.Location = new Point(37, 32);
            switchOpenMax.Name = "switchOpenMax";
            switchOpenMax.Size = new Size(90, 30);
            switchOpenMax.TabIndex = 6;
            switchOpenMax.UnCheckedSlideBackColor = Color.FromArgb(255, 255, 255);
            switchOpenMax.UnCheckedSlideBorderColor = Color.FromArgb(255, 255, 255);
            switchOpenMax.UnCheckedTextColor = Color.FromArgb(255, 255, 255);
            switchOpenMax.CheckedChanged += switchOpenMax_CheckedChanged;
            // 
            // txtOverMasterVolme
            // 
            txtOverMasterVolme.DecLength = 2;
            txtOverMasterVolme.InputType = HZH_Controls.TextInputType.Number;
            txtOverMasterVolme.Location = new Point(282, 37);
            txtOverMasterVolme.MaxValue = new decimal(new int[] { 1000000, 0, 0, 0 });
            txtOverMasterVolme.MinValue = new decimal(new int[] { 1000000, 0, 0, int.MinValue });
            txtOverMasterVolme.MyRectangle = new Rectangle(0, 0, 0, 0);
            txtOverMasterVolme.Name = "txtOverMasterVolme";
            txtOverMasterVolme.OldText = null;
            txtOverMasterVolme.PromptColor = Color.Gray;
            txtOverMasterVolme.PromptFont = new Font("微软雅黑", 15F, FontStyle.Regular, GraphicsUnit.Pixel);
            txtOverMasterVolme.PromptText = "";
            txtOverMasterVolme.RegexPattern = "";
            txtOverMasterVolme.Size = new Size(127, 23);
            txtOverMasterVolme.TabIndex = 3;
            txtOverMasterVolme.TextChanged += textBoxEx1_TextChanged;
            txtOverMasterVolme.KeyPress += txtMaxOpenValue_KeyPress;
            // 
            // swithGreaterSlaveTradeType
            // 
            swithGreaterSlaveTradeType.CheckedBackColor = Color.FromArgb(255, 0, 0);
            swithGreaterSlaveTradeType.CheckedSlideBackColor = Color.FromArgb(255, 255, 255);
            swithGreaterSlaveTradeType.CheckedText = "从品种多";
            swithGreaterSlaveTradeType.DisableBorderColor = Color.FromArgb(192, 192, 192);
            swithGreaterSlaveTradeType.DisableSlideBackColor = Color.FromArgb(255, 255, 255);
            swithGreaterSlaveTradeType.DisableSlideBorderColor = Color.FromArgb(255, 255, 255);
            swithGreaterSlaveTradeType.DisableTextColor = Color.FromArgb(192, 192, 192);
            swithGreaterSlaveTradeType.Font = new Font("宋体", 11F, FontStyle.Bold, GraphicsUnit.Point);
            swithGreaterSlaveTradeType.Location = new Point(617, 105);
            swithGreaterSlaveTradeType.Name = "swithGreaterSlaveTradeType";
            swithGreaterSlaveTradeType.Size = new Size(155, 30);
            swithGreaterSlaveTradeType.TabIndex = 5;
            swithGreaterSlaveTradeType.UnCheckedBackColor = SystemColors.ActiveBorder;
            swithGreaterSlaveTradeType.UnCheckedSlideBackColor = Color.FromArgb(255, 255, 255);
            swithGreaterSlaveTradeType.UnCheckedSlideBorderColor = Color.FromArgb(255, 255, 255);
            swithGreaterSlaveTradeType.UnCheckedText = "从品种空";
            swithGreaterSlaveTradeType.UnCheckedTextColor = Color.FromArgb(255, 255, 255);
            swithGreaterSlaveTradeType.CheckedChanged += swithGreaterSlaveTradeType_CheckedChanged;
            // 
            // label7
            // 
            label7.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            label7.Location = new Point(491, 32);
            label7.Name = "label7";
            label7.Size = new Size(66, 30);
            label7.TabIndex = 2;
            label7.Text = "从：";
            // 
            // switchGreaterMainTradeType
            // 
            switchGreaterMainTradeType.CheckedBackColor = Color.FromArgb(255, 0, 0);
            switchGreaterMainTradeType.CheckedSlideBackColor = Color.FromArgb(255, 255, 255);
            switchGreaterMainTradeType.CheckedText = "主品种多";
            switchGreaterMainTradeType.DisableBorderColor = Color.FromArgb(192, 192, 192);
            switchGreaterMainTradeType.DisableSlideBackColor = Color.FromArgb(255, 255, 255);
            switchGreaterMainTradeType.DisableSlideBorderColor = Color.FromArgb(255, 255, 255);
            switchGreaterMainTradeType.DisableTextColor = Color.FromArgb(192, 192, 192);
            switchGreaterMainTradeType.Font = new Font("宋体", 11F, FontStyle.Bold, GraphicsUnit.Point);
            switchGreaterMainTradeType.Location = new Point(398, 105);
            switchGreaterMainTradeType.Name = "switchGreaterMainTradeType";
            switchGreaterMainTradeType.Size = new Size(170, 30);
            switchGreaterMainTradeType.TabIndex = 4;
            switchGreaterMainTradeType.UnCheckedBackColor = SystemColors.ActiveBorder;
            switchGreaterMainTradeType.UnCheckedSlideBackColor = Color.FromArgb(255, 255, 255);
            switchGreaterMainTradeType.UnCheckedSlideBorderColor = Color.FromArgb(255, 255, 255);
            switchGreaterMainTradeType.UnCheckedText = "主品种空";
            switchGreaterMainTradeType.UnCheckedTextColor = Color.FromArgb(255, 255, 255);
            switchGreaterMainTradeType.CheckedChanged += switchGreaterMainTradeType_CheckedChanged;
            // 
            // label6
            // 
            label6.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            label6.Location = new Point(186, 32);
            label6.Name = "label6";
            label6.Size = new Size(125, 30);
            label6.TabIndex = 1;
            label6.Text = "主：";
            // 
            // label2
            // 
            label2.Location = new Point(316, 105);
            label2.Name = "label2";
            label2.Size = new Size(76, 40);
            label2.TabIndex = 2;
            label2.Text = "方向";
            // 
            // txtMaxOpenValue
            // 
            txtMaxOpenValue.Location = new Point(133, 105);
            txtMaxOpenValue.Name = "txtMaxOpenValue";
            txtMaxOpenValue.Size = new Size(105, 23);
            txtMaxOpenValue.TabIndex = 1;
            txtMaxOpenValue.TextChanged += txtMaxOpenValue_TextChanged;
            txtMaxOpenValue.KeyPress += txtMaxOpenValue_KeyPress;
            // 
            // label1
            // 
            label1.Location = new Point(39, 105);
            label1.Name = "label1";
            label1.Size = new Size(76, 23);
            label1.TabIndex = 0;
            label1.Text = "大于";
            // 
            // groupBox2
            // 
            groupBox2.Controls.Add(button2);
            groupBox2.Controls.Add(txtLessSlaveVolme);
            groupBox2.Controls.Add(txtLessMasterVolme);
            groupBox2.Controls.Add(label5);
            groupBox2.Controls.Add(label8);
            groupBox2.Controls.Add(switchOpenMin);
            groupBox2.Controls.Add(swtichMinSlaveTradeType);
            groupBox2.Controls.Add(swtichMinMainTradeType);
            groupBox2.Controls.Add(label3);
            groupBox2.Controls.Add(txtMinValue);
            groupBox2.Controls.Add(label4);
            groupBox2.Location = new Point(80, 318);
            groupBox2.Name = "groupBox2";
            groupBox2.Size = new Size(883, 282);
            groupBox2.TabIndex = 6;
            groupBox2.TabStop = false;
            groupBox2.Text = "小于";
            // 
            // button2
            // 
            button2.Location = new Point(37, 203);
            button2.Name = "button2";
            button2.Size = new Size(188, 36);
            button2.TabIndex = 11;
            button2.Text = "加仓面板";
            button2.UseVisualStyleBackColor = true;
            // 
            // txtLessSlaveVolme
            // 
            txtLessSlaveVolme.DecLength = 2;
            txtLessSlaveVolme.InputType = HZH_Controls.TextInputType.Number;
            txtLessSlaveVolme.Location = new Point(574, 82);
            txtLessSlaveVolme.MaxValue = new decimal(new int[] { 1000000, 0, 0, 0 });
            txtLessSlaveVolme.MinValue = new decimal(new int[] { 1000000, 0, 0, int.MinValue });
            txtLessSlaveVolme.MyRectangle = new Rectangle(0, 0, 0, 0);
            txtLessSlaveVolme.Name = "txtLessSlaveVolme";
            txtLessSlaveVolme.OldText = null;
            txtLessSlaveVolme.PromptColor = Color.Gray;
            txtLessSlaveVolme.PromptFont = new Font("微软雅黑", 15F, FontStyle.Regular, GraphicsUnit.Pixel);
            txtLessSlaveVolme.PromptText = "";
            txtLessSlaveVolme.RegexPattern = "";
            txtLessSlaveVolme.Size = new Size(127, 23);
            txtLessSlaveVolme.TabIndex = 10;
            txtLessSlaveVolme.TextChanged += txtLessSlaveVolme_TextChanged;
            txtLessSlaveVolme.KeyPress += txtMaxOpenValue_KeyPress;
            // 
            // txtLessMasterVolme
            // 
            txtLessMasterVolme.DecLength = 2;
            txtLessMasterVolme.InputType = HZH_Controls.TextInputType.Number;
            txtLessMasterVolme.Location = new Point(282, 82);
            txtLessMasterVolme.MaxValue = new decimal(new int[] { 1000000, 0, 0, 0 });
            txtLessMasterVolme.MinValue = new decimal(new int[] { 1000000, 0, 0, int.MinValue });
            txtLessMasterVolme.MyRectangle = new Rectangle(0, 0, 0, 0);
            txtLessMasterVolme.Name = "txtLessMasterVolme";
            txtLessMasterVolme.OldText = null;
            txtLessMasterVolme.PromptColor = Color.Gray;
            txtLessMasterVolme.PromptFont = new Font("微软雅黑", 15F, FontStyle.Regular, GraphicsUnit.Pixel);
            txtLessMasterVolme.PromptText = "";
            txtLessMasterVolme.RegexPattern = "";
            txtLessMasterVolme.Size = new Size(127, 23);
            txtLessMasterVolme.TabIndex = 9;
            txtLessMasterVolme.TextChanged += txtLessMasterVolme_TextChanged;
            txtLessMasterVolme.KeyPress += txtMaxOpenValue_KeyPress;
            // 
            // label5
            // 
            label5.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            label5.Location = new Point(491, 77);
            label5.Name = "label5";
            label5.Size = new Size(66, 30);
            label5.TabIndex = 8;
            label5.Text = "从：";
            // 
            // label8
            // 
            label8.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
            label8.Location = new Point(186, 77);
            label8.Name = "label8";
            label8.Size = new Size(125, 30);
            label8.TabIndex = 7;
            label8.Text = "主：";
            // 
            // switchOpenMin
            // 
            switchOpenMin.CheckedBackColor = Color.FromArgb(255, 0, 0);
            switchOpenMin.CheckedSlideBackColor = Color.FromArgb(255, 255, 255);
            switchOpenMin.DisableBorderColor = Color.FromArgb(192, 192, 192);
            switchOpenMin.DisableSlideBackColor = Color.FromArgb(255, 255, 255);
            switchOpenMin.DisableSlideBorderColor = Color.FromArgb(255, 255, 255);
            switchOpenMin.DisableTextColor = Color.FromArgb(192, 192, 192);
            switchOpenMin.Font = new Font("宋体", 11F, FontStyle.Bold, GraphicsUnit.Point);
            switchOpenMin.Location = new Point(37, 91);
            switchOpenMin.Name = "switchOpenMin";
            switchOpenMin.Size = new Size(90, 30);
            switchOpenMin.TabIndex = 6;
            switchOpenMin.UnCheckedSlideBackColor = Color.FromArgb(255, 255, 255);
            switchOpenMin.UnCheckedSlideBorderColor = Color.FromArgb(255, 255, 255);
            switchOpenMin.UnCheckedTextColor = Color.FromArgb(255, 255, 255);
            switchOpenMin.CheckedChanged += switchOpenMin_CheckedChanged;
            // 
            // swtichMinSlaveTradeType
            // 
            swtichMinSlaveTradeType.CheckedBackColor = Color.FromArgb(255, 0, 0);
            swtichMinSlaveTradeType.CheckedSlideBackColor = Color.FromArgb(255, 255, 255);
            swtichMinSlaveTradeType.CheckedText = "从品种多";
            swtichMinSlaveTradeType.DisableBorderColor = Color.FromArgb(192, 192, 192);
            swtichMinSlaveTradeType.DisableSlideBackColor = Color.FromArgb(255, 255, 255);
            swtichMinSlaveTradeType.DisableSlideBorderColor = Color.FromArgb(255, 255, 255);
            swtichMinSlaveTradeType.DisableTextColor = Color.FromArgb(192, 192, 192);
            swtichMinSlaveTradeType.Font = new Font("宋体", 11F, FontStyle.Bold, GraphicsUnit.Point);
            swtichMinSlaveTradeType.Location = new Point(617, 153);
            swtichMinSlaveTradeType.Name = "swtichMinSlaveTradeType";
            swtichMinSlaveTradeType.Size = new Size(167, 30);
            swtichMinSlaveTradeType.TabIndex = 5;
            swtichMinSlaveTradeType.UnCheckedBackColor = SystemColors.ActiveBorder;
            swtichMinSlaveTradeType.UnCheckedSlideBackColor = Color.FromArgb(255, 255, 255);
            swtichMinSlaveTradeType.UnCheckedSlideBorderColor = Color.FromArgb(255, 255, 255);
            swtichMinSlaveTradeType.UnCheckedText = "从品种空";
            swtichMinSlaveTradeType.UnCheckedTextColor = Color.FromArgb(255, 255, 255);
            swtichMinSlaveTradeType.CheckedChanged += swtichMinSlaveTradeType_CheckedChanged;
            // 
            // swtichMinMainTradeType
            // 
            swtichMinMainTradeType.CheckedBackColor = Color.FromArgb(255, 0, 0);
            swtichMinMainTradeType.CheckedSlideBackColor = Color.FromArgb(255, 255, 255);
            swtichMinMainTradeType.CheckedText = "主品种多";
            swtichMinMainTradeType.DisableBorderColor = Color.FromArgb(192, 192, 192);
            swtichMinMainTradeType.DisableSlideBackColor = Color.FromArgb(255, 255, 255);
            swtichMinMainTradeType.DisableSlideBorderColor = Color.FromArgb(255, 255, 255);
            swtichMinMainTradeType.DisableTextColor = Color.FromArgb(192, 192, 192);
            swtichMinMainTradeType.Font = new Font("宋体", 11F, FontStyle.Bold, GraphicsUnit.Point);
            swtichMinMainTradeType.Location = new Point(417, 153);
            swtichMinMainTradeType.Name = "swtichMinMainTradeType";
            swtichMinMainTradeType.Size = new Size(152, 30);
            swtichMinMainTradeType.TabIndex = 4;
            swtichMinMainTradeType.UnCheckedBackColor = SystemColors.ActiveBorder;
            swtichMinMainTradeType.UnCheckedSlideBackColor = Color.FromArgb(255, 255, 255);
            swtichMinMainTradeType.UnCheckedSlideBorderColor = Color.FromArgb(255, 255, 255);
            swtichMinMainTradeType.UnCheckedText = "主品种空";
            swtichMinMainTradeType.UnCheckedTextColor = Color.FromArgb(255, 255, 255);
            swtichMinMainTradeType.CheckedChanged += swtichMinMainTradeType_CheckedChanged;
            // 
            // label3
            // 
            label3.Location = new Point(316, 153);
            label3.Name = "label3";
            label3.Size = new Size(76, 39);
            label3.TabIndex = 2;
            label3.Text = "方向";
            // 
            // txtMinValue
            // 
            txtMinValue.Location = new Point(133, 153);
            txtMinValue.Name = "txtMinValue";
            txtMinValue.Size = new Size(135, 23);
            txtMinValue.TabIndex = 1;
            txtMinValue.Click += txtMinValue_Click;
            txtMinValue.TextChanged += txtMinValue_TextChanged;
            txtMinValue.KeyPress += txtMinValue_KeyPress;
            // 
            // label4
            // 
            label4.Location = new Point(32, 153);
            label4.Name = "label4";
            label4.Size = new Size(95, 30);
            label4.TabIndex = 0;
            label4.Text = "小于";
            // 
            // buttonExt1
            // 
            buttonExt1.Animation.Options.AllTransformTime = 250D;
            buttonExt1.Animation.Options.Data = null;
            buttonExt1.BackColor = Color.OliveDrab;
            buttonExt1.FlatAppearance.BorderSize = 0;
            buttonExt1.Location = new Point(548, 606);
            buttonExt1.Name = "buttonExt1";
            buttonExt1.Size = new Size(100, 40);
            buttonExt1.TabIndex = 7;
            buttonExt1.Text = "保存";
            buttonExt1.UseVisualStyleBackColor = true;
            buttonExt1.Click += buttonExt1_Click;
            // 
            // buttonExt2
            // 
            buttonExt2.Animation.Options.AllTransformTime = 250D;
            buttonExt2.Animation.Options.Data = null;
            buttonExt2.BackColor = Color.OliveDrab;
            buttonExt2.FlatAppearance.BorderSize = 0;
            buttonExt2.Location = new Point(706, 606);
            buttonExt2.Name = "buttonExt2";
            buttonExt2.Size = new Size(100, 40);
            buttonExt2.TabIndex = 8;
            buttonExt2.Text = "取消";
            buttonExt2.UseVisualStyleBackColor = true;
            buttonExt2.Click += buttonExt2_Click;
            // 
            // OpenCondition
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(975, 726);
            Controls.Add(buttonExt2);
            Controls.Add(buttonExt1);
            Controls.Add(groupBox2);
            Controls.Add(groupBox1);
            Name = "OpenCondition";
            Text = "开仓面板";
            Load += OpenCondition_Load_1;
            groupBox1.ResumeLayout(false);
            groupBox1.PerformLayout();
            groupBox2.ResumeLayout(false);
            groupBox2.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private GroupBox groupBox1;
        private TextBox txtMaxOpenValue;
        private Label label1;
        private Label label2;
        private UI.hml.控件.SwitchButtonExt swithGreaterSlaveTradeType;
        private UI.hml.控件.SwitchButtonExt switchGreaterMainTradeType;
        private GroupBox groupBox2;
        private UI.hml.控件.SwitchButtonExt swtichMinSlaveTradeType;
        private UI.hml.控件.SwitchButtonExt swtichMinMainTradeType;
        private Label label3;
        private TextBox txtMinValue;
        private Label label4;
        private UI.hml.控件.SwitchButtonExt switchOpenMax;
        private UI.hml.控件.SwitchButtonExt switchOpenMin;
        private UI.hml.控件.ButtonExt buttonExt1;
        private UI.hml.控件.ButtonExt buttonExt2;
        private Label label7;
        private Label label6;
        private HZH_Controls.Controls.TextBoxEx txtOverSlaveVolme;
        private HZH_Controls.Controls.TextBoxEx txtOverMasterVolme;
        private HZH_Controls.Controls.TextBoxEx txtLessSlaveVolme;
        private HZH_Controls.Controls.TextBoxEx txtLessMasterVolme;
        private Label label5;
        private Label label8;
        private Button button1;
        private Button button2;
    }
}