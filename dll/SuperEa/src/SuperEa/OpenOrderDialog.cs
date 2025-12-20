using Common;
using Common.Helper;

using System;
using System.IO;
using System.Windows.Forms;

namespace SuperEa
{
    public partial class OpenOrderDialog : Form
    {
        public OpenOrderDialog()
        {
            // 设置对话框属性
            if (openFileDialog1 == null)
            {
                openFileDialog1 = new OpenFileDialog();
            }
            openFileDialog1.Title = "选择要上传的分析文档"; // 设置对话框标题:cite[3]:cite[9]
            openFileDialog1.Filter = "所有文件 (*.*)|*.*"; // 设置文件过滤器:cite[3]:cite[9]
            // 设置初始目录:cite[3]:cite[9]
            openFileDialog1.Multiselect = false; // 设置是否为多选:cite[6]
            InitializeComponent();
        }

        private async void btnBuy_BtnClick(object sender, EventArgs e)
        {
            if(InteractionHelper.IsBackTest)
            {
                await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.Buy(), res =>
                {
                  
                });
            }
            else
            {
                if (txtHangqing.Text.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("行情分析不能为空");
                    return;
                }
                if (txtYinkuibi.Text.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("盈亏比分析不能为空");
                    return;
                }


                // 显示对话框并检查结果
                if (openFileDialog1.ShowDialog() == DialogResult.OK)
                {
                    string selectedFilePath = openFileDialog1.FileName;
                    // 这里可以处理选中的文件

                    var dire = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Tmp");

                    if (!Directory.Exists(dire))
                    {
                        Directory.CreateDirectory(dire);
                    }
                    var filePath = Path.Combine(dire, DateTime.Now.ToString("yyyyMMddHHmmss") + ".md");
                    SaveStreamToFile(openFileDialog1.OpenFile(), filePath);
                    MessageBox.Show($"选中的文件是：{openFileDialog1.SafeFileName}  文件上传成功");
                    AutoCloseMessageBox.Show("请先深呼吸,你确定你不是情绪交易", "提示", 30, async () =>
                    {
                        await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.Buy(), res =>
                        {
                            txtYinkuibi.Text = "";
                            txtHangqing.Text = "";
                        });
                    });
                }
            }
          

        }

        private async void btnSell_BtnClickAsync(object sender, EventArgs e)
        {
            if (InteractionHelper.IsBackTest)
            {
                await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.Sell(), res =>
                {
               
                });
            }
            else
            {
                if (txtHangqing.Text.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("行情分析不能为空");
                    return;
                }
                if (txtYinkuibi.Text.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("盈亏比分析不能为空");
                    return;
                }


                // 显示对话框并检查结果
                if (openFileDialog1.ShowDialog() == DialogResult.OK)
                {
                    string selectedFilePath = openFileDialog1.FileName;
                    // 这里可以处理选中的文件

                    var dire = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Tmp");

                    if (!Directory.Exists(dire))
                    {
                        Directory.CreateDirectory(dire);
                    }
                    var filePath = Path.Combine(dire, DateTime.Now.ToString("yyyyMMddHHmmss") + ".md");
                    SaveStreamToFile(openFileDialog1.OpenFile(), filePath);
                    MessageBox.Show($"选中的文件是：{openFileDialog1.SafeFileName}  文件上传成功");
                    AutoCloseMessageBox.Show("请先深呼吸,你确定你不是情绪交易", "提示", 30, async () =>
                    {
                        await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.Sell(), res =>
                        {
                            txtYinkuibi.Text = "";
                            txtHangqing.Text = "";
                        });
                    });
                }
            }
       

        }

        private async void buttonExt2_Click(object sender, EventArgs e)
        {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.CloseAllBuyOrder(), res =>
            {

            });
        }

        private async void buttonExt3_Click(object sender, EventArgs e)
        {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.CloseAllSellOrder(), res =>
            {

            });
        }

        private async void buttonExt4_Click(object sender, EventArgs e)
        {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.CloseAllOrder(), res =>
            {

            });
        }

        private void OpenOrderDialog_Load(object sender, EventArgs e)
        {

        }

        private void groupPanelExt1_Click(object sender, EventArgs e)
        {

        }

        private async void btnGuaBuy_Click(object sender, EventArgs e)
        {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.GuaBuy() + "?" + txtGuaStartPrice.Text, res =>
            {

            });
        }

        private async void txtGuaSell_Click(object sender, EventArgs e)
        {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.GuaSell() + "?" + txtGuaStartPrice.Text, res =>
            {

            });
        }

        public static void SaveStreamToFile(Stream stream, string filePath)
        {
            // 确保流的位置在开始（如果流支持寻址）
            if (stream.CanSeek)
            {
                stream.Seek(0, SeekOrigin.Begin);
            }

            // 使用FileStream将流写入文件
            using (FileStream fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write))
            {
                stream.CopyTo(fileStream);
            }
        }
    }



    public class AutoCloseMessageBox : Form
    {
        private Label messageLabel;
        private Button okButton;
        private Button cancleButton;
        private System.Windows.Forms.Timer countdownTimer;
        private int remainingSeconds;
        private string originalButtonText;
        private Action _action;
        public AutoCloseMessageBox(string text, string caption, int seconds, Action action)
        {
            InitializeComponents();
            this.Text = caption;
            messageLabel.Text = text;
            remainingSeconds = seconds;
            originalButtonText = okButton.Text;
            UpdateButtonText();
            _action = action;
            // 设置定时器
            countdownTimer = new System.Windows.Forms.Timer();
            countdownTimer.Interval = 1000; // 1秒
            countdownTimer.Tick += CountdownTimer_Tick;
            countdownTimer.Start();
        }

        private void InitializeComponents()
        {
            this.ClientSize = new System.Drawing.Size(400, 150);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;

            messageLabel = new Label();
            messageLabel.Location = new System.Drawing.Point(20, 20);
            messageLabel.Size = new System.Drawing.Size(360, 60);
            messageLabel.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;

            okButton = new Button();
            okButton.Location = new System.Drawing.Point(160, 100);
            okButton.Size = new System.Drawing.Size(80, 30);
            okButton.Text = "确定";
            okButton.Click += OkButton_Click;

            okButton.Enabled = false;

            cancleButton = new Button();
            cancleButton.Location = new System.Drawing.Point(260, 100);
            cancleButton.Size = new System.Drawing.Size(80, 30);
            cancleButton.Text = "取消";
            cancleButton.Click += CancleButton_Click;


            this.Controls.Add(messageLabel);
            this.Controls.Add(okButton);
            this.Controls.Add(cancleButton);
        }

        private void CountdownTimer_Tick(object sender, EventArgs e)
        {
            remainingSeconds--;

            if (remainingSeconds <= 0)
            {
                countdownTimer.Stop();
                okButton.Enabled = true;


            }
            else
            {
                okButton.Enabled = false;
                UpdateButtonText();
            }
        }

        private void UpdateButtonText()
        {
            okButton.Text = $"{originalButtonText} ({remainingSeconds}秒)";
        }

        private void OkButton_Click(object sender, EventArgs e)
        {
            countdownTimer.Stop();
            this.DialogResult = DialogResult.OK;
            _action?.Invoke();
            this.Close();
        }
        private void CancleButton_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        // 静态方法，模拟 MessageBox.Show
        public static DialogResult Show(string text, string caption, int seconds, Action acion)
        {
            using (var form = new AutoCloseMessageBox(text, caption, seconds, acion))
            {
                return form.ShowDialog();

            }
        }
    }
}
