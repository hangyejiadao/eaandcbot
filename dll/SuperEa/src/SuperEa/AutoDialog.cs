using System;
using System.IO;
using System.Windows.Forms;

using Common;
using Common.Entities;

using Newtonsoft.Json;

namespace SuperEa {
    public partial class AutoDialog : Form {
        public Data mData;
        public Action<Data> mCallBack;

        public AutoDialog(Data data) {
            CheckForIllegalCrossThreadCalls = false;
            MaximizeBox = false;
            mData = data;
            InitializeComponent();

        }
        public AutoDialog() {
            CheckForIllegalCrossThreadCalls = false;
            MaximizeBox = false;
            mData = new Data();
            mData.Init();
            InitializeComponent();
            Console.WriteLine();
        }

        #region 隐藏关闭按钮的代码
        private const int CP_NOCLOSE_BUTTON = 0x200;
        protected override CreateParams CreateParams {
            get {
                CreateParams myCp = base.CreateParams;
                myCp.ClassStyle = myCp.ClassStyle | CP_NOCLOSE_BUTTON;
                return myCp;
            }
        }
        # endregion

        private void switchExt3_CheckedChanged(object sender, WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventArgs e) {
            mData.IsOpenBuy = e.Checked;
        }

        private void buttonExt1_Click(object sender, EventArgs e) {
            Action<Data> action = (data) => {
                mData = data;
            };
            //仓位设置 
            PositionsSet set = new PositionsSet(mData, action);
            set.Show();

        }

        private void buttonExt8_Click(object sender, EventArgs e) {
            //条件开仓 
            Action<Data> CallBack = (data) => {
                mData = data;
            };
            OpenOrderCondition openOrderCondition = new OpenOrderCondition(mData, CallBack);
            openOrderCondition.ShowDialog();
        }

        private void isOpenSell_CheckedChanged(object sender, WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventArgs e) {
            mData.IsOpenSell = e.Checked;
        }

        private void isCloseBuy_CheckedChanged(object sender, WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventArgs e) {
            mData.IsCloseBuy = e.Checked;
        }

        private void isCloseSell_CheckedChanged(object sender, WinformControlLibraryExtension.SwitchButtonExt.CheckedChangedEventArgs e) {
            mData.IsCloseSell = e.Checked;
        }

        private void btnSaveConfig_Click(object sender, EventArgs e) {
            var json = JsonConvert.SerializeObject(mData);
            SaveFileDialog sfd = new SaveFileDialog();
            //设置保存文件对话框的标题
            sfd.Title = "请选择要保存的文件路径";
            //初始化保存目录，默认exe文件目录
            sfd.InitialDirectory = Application.StartupPath;
            //设置保存文件的类型
            sfd.Filter = "文本文件|*.json|所有文件|*.*";
            if (sfd.ShowDialog() == DialogResult.OK) {
                //获得保存文件的路径
                string filePath = sfd.FileName;
                File.WriteAllText(filePath, json);
                //保存 
            }
        }

        private async void buttonExt1_Click_1(object sender, EventArgs e) {
            OpenFileDialog fileDialog = new OpenFileDialog();
            fileDialog.Multiselect = true;
            fileDialog.Title = "请选择文件";
            fileDialog.Filter = "所有文件(*.*)|*.*";
            if (fileDialog.ShowDialog() == DialogResult.OK) {
                string file = fileDialog.FileName;
                using (var stream = fileDialog.OpenFile()) {
                    StreamReader reader = new StreamReader(stream);
                    string text = await reader.ReadToEndAsync();
                    Console.WriteLine(text);
                    var jsonDe = JsonConvert.DeserializeObject<Data>(text);
                    mData = jsonDe;
                    Init(mData);
                }
                MessageBox.Show("已选择文件:" + file, "选择文件提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }


        }

        private void AutoDialog_Load(object sender, EventArgs e) {
            var res = Test1.Abc();
            MessageBox.Show(res.ToString());
            Init(mData);

        }


        private void Init(Data data) {
            isOpenBuy.Checked = data.IsOpenBuy;
            isOpenSell.Checked = data.IsOpenSell;
            isCloseBuy.Checked = data.IsCloseBuy;
            isCloseSell.Checked = data.IsCloseSell;
            mData = data;
        }

        private void buttonExt2_Click(object sender, EventArgs e) {


        }

        private void btnIndicator_Click(object sender, EventArgs e) {
            Statistic statistic = new Statistic();
            if (!statistic.IsDisposed) {
                statistic.Show();
            } else {
                statistic = new Statistic();
                statistic.Show();
            }
        }

        public void SetSymbol(string symbol) {
            lblSymbol.Text = symbol;
        }
        public void SetAskBidPrice(double ask, double bid, double banlance, double profit) {

            AskLabel.Invoke((MethodInvoker)delegate { AskLabel.Text = ask.ToString(); });
            BidLabel.Invoke((MethodInvoker)delegate { BidLabel.Text = bid.ToString(); });
            txtBalance.Invoke((MethodInvoker)delegate { txtBalance.Text = banlance.ToString(); });
            txtProfit.Invoke((MethodInvoker)delegate { txtProfit.Text = profit.ToString(); });
        }

        public void WriteTextSafe(double ask, double bid) {

            AskLabel.Text = ask.ToString();
            BidLabel.Text = bid.ToString();
        }

        private async void buttonExt2_Click_1(object sender, EventArgs e) {
            //  if (MessageBox.Show("你确定要平掉所有多单?") == DialogResult.OK)
            {

                await InteractionHelper.Request("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.CloseAllBuyOrder(), (res) => {
                    if (res == "OK") {
                        MessageBox.Show("操作成功");
                    }
                });
            }
        }

        private async void buttonExt3_ClickAsync(object sender, EventArgs e) {
            //   if (MessageBox.Show("你确定要平掉所有空单?") == DialogResult.OK)
            {
                await InteractionHelper.Request("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.CloseAllSellOrder(), (res) => {
                    if (res == "OK") {
                        MessageBox.Show("操作成功");
                    }
                });
            }
        }

        private async void buttonExt4_Click(object sender, EventArgs e) {
            // if (MessageBox.Show("你确定要平掉所有订单?") == DialogResult.OK)
            {
                var data = NotifyAAA.Test();
                MessageBox.Show(data);
                await InteractionHelper.Request("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.CloseAllOrder(), (res) => {
                    if (res == "OK") {
                        MessageBox.Show("操作成功");
                    }
                });
            }
        }

        private void buttonExt5_Click(object sender, EventArgs e) {
            InteractionHelper.SaveDefault();
        }

        private async void btnBuy_BtnClick(object sender, EventArgs e) {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.Buy(), (res) => {
                if (res == "OK") {
                    MessageBox.Show("开仓成功");
                }
            });
        }

        private async void btnSell_BtnClick(object sender, EventArgs e) {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.Sell(), (res) => {
                if (res == "OK") {
                    MessageBox.Show("开仓成功");
                }
            });
        }

        private void buttonExt7_Click(object sender, EventArgs e) {

        }

        private void buttonExt6_Click(object sender, EventArgs e) {
            var res = NotifyAAA.Test();
            MessageBox.Show(res);
            TestForm d = new TestForm();
            d.ShowDialog();
        }
    }
}
