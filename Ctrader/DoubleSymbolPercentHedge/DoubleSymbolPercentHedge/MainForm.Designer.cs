using System.Drawing;

namespace DoubleSymbolPercentHedge.Enums;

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
        lblMainSymbol = new Label();
        label3 = new Label();
        button1 = new Button();
        label2 = new Label();
        lblSlaveSymbol = new Label();
        label4 = new Label();
        label5 = new Label();
        label6 = new Label();
        label7 = new Label();
        label8 = new Label();
        label9 = new Label();
        label10 = new Label();
        SuspendLayout();
        // 
        // label1
        // 
        label1.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
        label1.Location = new Point(69, 43);
        label1.Name = "label1";
        label1.Size = new Size(85, 28);
        label1.TabIndex = 3;
        label1.Text = "主品种:";
        // 
        // lblMainSymbol
        // 
        lblMainSymbol.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
        lblMainSymbol.Location = new Point(180, 43);
        lblMainSymbol.Name = "lblMainSymbol";
        lblMainSymbol.Size = new Size(85, 28);
        lblMainSymbol.TabIndex = 5;
        lblMainSymbol.Text = "主品种:";
        // 
        // label3
        // 
        label3.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
        label3.Location = new Point(69, 86);
        label3.Name = "label3";
        label3.Size = new Size(75, 30);
        label3.TabIndex = 7;
        label3.Text = "Ask:";
        // 
        // button1
        // 
        button1.Location = new Point(69, 231);
        button1.Name = "button1";
        button1.Size = new Size(75, 23);
        button1.TabIndex = 19;
        button1.Text = "button1";
        button1.UseVisualStyleBackColor = true;
        button1.Click += button1_Click;
        // 
        // label2
        // 
        label2.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
        label2.Location = new Point(396, 43);
        label2.Name = "label2";
        label2.Size = new Size(85, 28);
        label2.TabIndex = 20;
        label2.Text = "从品种:";
        // 
        // lblSlaveSymbol
        // 
        lblSlaveSymbol.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
        lblSlaveSymbol.Location = new Point(515, 43);
        lblSlaveSymbol.Name = "lblSlaveSymbol";
        lblSlaveSymbol.Size = new Size(85, 28);
        lblSlaveSymbol.TabIndex = 21;
        lblSlaveSymbol.Text = "主品种:";
        // 
        // label4
        // 
        label4.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
        label4.Location = new Point(69, 131);
        label4.Name = "label4";
        label4.Size = new Size(75, 30);
        label4.TabIndex = 22;
        label4.Text = "Ask:";
        // 
        // label5
        // 
        label5.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
        label5.Location = new Point(180, 86);
        label5.Name = "label5";
        label5.Size = new Size(75, 30);
        label5.TabIndex = 23;
        label5.Text = "Ask:";
        // 
        // label6
        // 
        label6.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
        label6.Location = new Point(180, 131);
        label6.Name = "label6";
        label6.Size = new Size(75, 30);
        label6.TabIndex = 24;
        label6.Text = "Ask:";
        // 
        // label7
        // 
        label7.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
        label7.Location = new Point(507, 131);
        label7.Name = "label7";
        label7.Size = new Size(75, 30);
        label7.TabIndex = 28;
        label7.Text = "Ask:";
        // 
        // label8
        // 
        label8.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
        label8.Location = new Point(507, 86);
        label8.Name = "label8";
        label8.Size = new Size(75, 30);
        label8.TabIndex = 27;
        label8.Text = "Ask:";
        // 
        // label9
        // 
        label9.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
        label9.Location = new Point(396, 131);
        label9.Name = "label9";
        label9.Size = new Size(75, 30);
        label9.TabIndex = 26;
        label9.Text = "Ask:";
        // 
        // label10
        // 
        label10.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Point);
        label10.Location = new Point(396, 86);
        label10.Name = "label10";
        label10.Size = new Size(75, 30);
        label10.TabIndex = 25;
        label10.Text = "Ask:";
        // 
        // MainForm
        // 
        AutoScaleDimensions = new SizeF(7F, 17F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(800, 450);
        Controls.Add(label7);
        Controls.Add(label8);
        Controls.Add(label9);
        Controls.Add(label10);
        Controls.Add(label6);
        Controls.Add(label5);
        Controls.Add(label4);
        Controls.Add(lblSlaveSymbol);
        Controls.Add(label2);
        Controls.Add(button1);
        Controls.Add(label3);
        Controls.Add(lblMainSymbol);
        Controls.Add(label1);
        Name = "MainForm";
        Text = "Form1";
        Load += MainForm_Load;
        ResumeLayout(false);
    }

    #endregion
    private Label label1;
    private Label lblMainSymbol;
    private Label label3;
    private Button button1;
    private Label label2;
    private Label lblSlaveSymbol;
    private Label label4;
    private Label label5;
    private Label label6;
    private Label label7;
    private Label label8;
    private Label label9;
    private Label label10;
}
