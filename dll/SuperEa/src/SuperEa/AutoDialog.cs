using Common.Entities;

using Newtonsoft.Json;

using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SuperEa
{
    public partial class AutoDialog : Form
    {
        public Data mData;
        public Action<Data> mCallBack;

        public AutoDialog(Data data)
        {
            MaximizeBox = false;
            mData = data;
            InitializeComponent();

        }
        public AutoDialog()
        {
            MaximizeBox = false;
            mData = new Data();
            InitializeComponent();

        }

        #region 隐藏关闭按钮的代码
        private const int CP_NOCLOSE_BUTTON = 0x200;
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams myCp = base.CreateParams;
                myCp.ClassStyle = myCp.ClassStyle | CP_NOCLOSE_BUTTON;
                return myCp;
            }
        }
        # endregion

        private void switchExt3_CheckedChanged(object sender, WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventArgs e)
        {
            mData.IsOpenBuy = e.Checked;
        }

        private void buttonExt1_Click(object sender, EventArgs e)
        {
            Action<Data> action = (data) =>
            {
                mData = data;
            };
            //仓位设置 
            PositionsSet set = new PositionsSet(mData, action);
            set.Show();

        }

        private void buttonExt8_Click(object sender, EventArgs e)
        {
            //条件开仓 
            Action<Data> CallBack = (data) =>
            {
                mData = data;
            };
            OpenOrderCondition openOrderCondition = new OpenOrderCondition(mData, CallBack);
            openOrderCondition.ShowDialog();
        }

        private void isOpenSell_CheckedChanged(object sender, WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventArgs e)
        {
            mData.IsOpenSell = e.Checked;
        }

        private void isCloseBuy_CheckedChanged(object sender, WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventArgs e)
        {
            mData.IsCloseBuy = e.Checked;
        }

        private void isCloseSell_CheckedChanged(object sender, WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventArgs e)
        {
            mData.IsCloseSell = e.Checked;
        }

        private async void btnSaveConfig_Click(object sender, EventArgs e)
        {
            var json = JsonConvert.SerializeObject(mData);
            SaveFileDialog sfd = new SaveFileDialog();
            //设置保存文件对话框的标题
            sfd.Title = "请选择要保存的文件路径";
            //初始化保存目录，默认exe文件目录
            sfd.InitialDirectory = Application.StartupPath;
            //设置保存文件的类型
            sfd.Filter = "文本文件|*.json|所有文件|*.*";
            if (sfd.ShowDialog() == DialogResult.OK)
            {
                //获得保存文件的路径
                string filePath = sfd.FileName;
                //保存
                using (FileStream fsWrite = new FileStream(filePath, FileMode.OpenOrCreate, FileAccess.Write))
                {
                    byte[] buffer = Encoding.Default.GetBytes(json);
                    await fsWrite.WriteAsync(buffer, 0, buffer.Length);
                }
            }
        }

        private async void buttonExt1_Click_1(object sender, EventArgs e)
        {
            OpenFileDialog fileDialog = new OpenFileDialog();
            fileDialog.Multiselect = true;
            fileDialog.Title = "请选择文件";
            fileDialog.Filter = "所有文件(*.*)|*.*";
            if (fileDialog.ShowDialog() == DialogResult.OK)
            {
                string file = fileDialog.FileName;
                using (var stream = fileDialog.OpenFile())
                {
                    StreamReader reader = new StreamReader(stream);
                    string text = await reader.ReadToEndAsync();
                    Console.WriteLine(text);
                    mData = JsonConvert.DeserializeObject<Data>(text);
                    Init(mData);
                }
                MessageBox.Show("已选择文件:" + file, "选择文件提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }


        }

        private void AutoDialog_Load(object sender, EventArgs e)
        {
            InteractionHelper.GetLog().Warn("开始初始化");
            Init(mData);
            InteractionHelper.GetLog().Warn("初始化结束");
        }


        private void Init(Data data)
        {
            isOpenBuy.Checked = data.IsOpenBuy;
            isOpenSell.Checked = data.IsOpenSell;
            isCloseBuy.Checked = data.IsCloseBuy;
            isCloseSell.Checked = data.IsCloseSell;
            mData = data;
        }

        private void buttonExt2_Click(object sender, EventArgs e)
        {


        }

        private void btnIndicator_Click(object sender, EventArgs e)
        {
            Statistic statistic = new Statistic();
            statistic.Show();
        }


        public void SetAskBidPrice(double ask, double bid)
        {
            AskLabel.Text = ask.ToString();
            BidLabel.Text = bid.ToString();
            var threadParameters = new System.Threading.ThreadStart(delegate { WriteTextSafe(ask, bid); });
            var thread2 = new System.Threading.Thread(threadParameters);
            thread2.Start();
        }

        public void WriteTextSafe(double ask, double bid)
        {
            if (AskLabel.InvokeRequired)
            {
                // Call this same method but append THREAD2 to the text
                Action safeWrite = delegate { WriteTextSafe(ask, bid); };
                AskLabel.Invoke(safeWrite);
            }
            else
                AskLabel.Text = ask.ToString();


            if (BidLabel.InvokeRequired)
            {
                // Call this same method but append THREAD2 to the text
                Action safeWrite = delegate { WriteTextSafe(ask, bid); };
                BidLabel.Invoke(safeWrite);
            }
            else
                BidLabel.Text = bid.ToString();
        }
    }
}
