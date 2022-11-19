using AddPosition;

using Common;
using Common.Entities;

using Helper;

using HZH_Controls.Controls;

using Newtonsoft.Json;

using Snowflake;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

using Test.UC;

namespace SuperEa {
    public partial class AutoDialog : Form {


        public StrategySummary StrategySummary = new StrategySummary() {
            Strategies = new List<Strategy>() {
                new Strategy() {
                    Id=snowFlake.NextId()
                }
            },

        };
        public Action<Strategy> mCallBack;
        private static SnowFlake snowFlake = new SnowFlake(1, 1);

        public AutoDialog(StrategySummary _strategySummary) {
            StrategySummary = _strategySummary;
            CheckForIllegalCrossThreadCalls = false;
            MaximizeBox = false;
            StrategySummary.Strategies = new List<Strategy>() {
                 new Strategy() {
                    Id=snowFlake.NextId()
                }
            };
            InitializeComponent();
            LoadStrategy(StrategySummary.Strategies);
        }
        public AutoDialog() {
            CheckForIllegalCrossThreadCalls = false;
            MaximizeBox = false;

            StrategySummary.Strategies = new List<Strategy>() {
                 new Strategy() {
                    Id=snowFlake.NextId()
                }
            };
            InitializeComponent();

            LoadStrategy(StrategySummary.Strategies);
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
        #endregion


        private void buttonExt1_Click(object sender, EventArgs e) {
            Action<StrategySummary> action = (data) => {
                StrategySummary = data;
            };
            //仓位设置 

            PositionsSet mpositionset = new PositionsSet(StrategySummary, action);
            mpositionset.ShowDialog();

        }
        /// <summary>
        /// 添加策略
        /// 
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void buttonExt8_Click(object sender, EventArgs e) {
            //条件开仓 
            Action<Strategy> CallBack = (data) => {
                //= data;
                data.CreateTime = DateTime.Now;
                StrategySummary.Strategies.Add(data);
                LoadStrategy(StrategySummary.Strategies);
            };
            var strategy = new Strategy();
            strategy.Id = snowFlake.NextId();
            strategy.Init();
            OpenOrderCondition openOrderCondition = new OpenOrderCondition(strategy, CallBack);
            openOrderCondition.ShowDialog();

        }


        /// <summary>
        /// 保存设置
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void btnSaveConfig_Click(object sender, EventArgs e) {
            var json = JsonConvert.SerializeObject(StrategySummary);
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
                    var jsonDe = JsonConvert.DeserializeObject<StrategySummary>(text);
                    StrategySummary = jsonDe;
                    //Init(mData);
                }
                MessageBox.Show("已选择文件:" + file, "选择文件提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }


        }

        private void AutoDialog_Load(object sender, EventArgs e) {

            //   Init(mData);

        }
        private void LoadStrategy(IList<Strategy> datas) {
            List<DataGridViewColumnEntity> lstCulumns = new List<DataGridViewColumnEntity>();
            lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "Id", HeadText = "编号", Width = 270, WidthType = SizeType.Absolute });
            lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "StrategyName", HeadText = "策略名字", Width = 200, WidthType = SizeType.Absolute });
            lstCulumns.Add(new DataGridViewColumnEntity() { DataField = "CreateTimeDes", HeadText = "创建时间", Width = 200, WidthType = SizeType.Absolute });
            lstCulumns.Add(new DataGridViewColumnEntity() {
                Width = 255,
                HeadText = "操作",
                WidthType = SizeType.Absolute,
                CustomCellType = typeof(GridTable_CustomCell),
                EventHanders = new List<DataGridViewRowCustomEventHandler>() {
                    (e,a)=>{
                        if (a.EventName=="Delete") {
                            if (e!=null&&e is Strategy ms){
                                  var tem = StrategySummary.Strategies.FirstOrDefault(x => x.Id ==ms.Id);
                                  StrategySummary.Strategies.Remove(tem);
                                LoadStrategy(StrategySummary.Strategies);
                             }
                        }else if (a.EventName=="Modify") {
                                if (e != null) {
                                    if (e is Strategy strategy) {
                                    Action<Strategy> call = t => {
                                        var tem= StrategySummary.Strategies.FirstOrDefault(x=>x.Id==strategy.Id);
                                        var index= StrategySummary.Strategies.IndexOf(tem);
                                        StrategySummary.Strategies[index]=t;
                                        LoadStrategy(StrategySummary.Strategies);
                                    };
                                        OpenOrderCondition dialog = new OpenOrderCondition(strategy, call);
                                        dialog.ShowDialog();

                                    }
                                  }
                            }
                        }
                }
            });
            this.mStrategyData.Columns = lstCulumns;
            this.mStrategyData.IsShowCheckBox = false;
            this.mStrategyData.DataSource = StrategySummary.Strategies;
        }

        private void Init(Strategy data) {
            //isOpenBuy.Checked = data.IsOpenBuy;
            //isOpenSell.Checked = data.IsOpenSell;
            //isCloseBuy.Checked = data.IsCloseBuy;
            //isCloseSell.Checked = data.IsCloseSell;


            var gua = new GuaModel();
            //txtGuaCount.Text = gua.GuaCount.ToString();
            //txtGuaInterval.Text = gua.GuaInterval.ToString();
            //txtGuaLot.Text = gua.GuaLot.ToString();
            //txtGuaSl.Text = gua.GuaSl.ToString();
            //txtGuaTp.Text = gua.GuaTp.ToString();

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
            await InteractionHelper.Request("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.CloseAllOrder(), (res) => {
                if (res == "OK") {
                    MessageBox.Show("操作成功");
                }
            });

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



        private void buttonExt6_Click_1(object sender, EventArgs e) {
            NotifyHelper.Notify("四人组", "asdfasdf");
        }

        private async void btnGuaBuy_Click(object sender, EventArgs e) {
            var result = ValidateGua();
            if (result) {
                var dto = new GuaModel() {
                    //GuaCount = txtGuaCount.Text.StringToInt(),
                    //GuaInterval = txtGuaInterval.Text.StringToInt(),
                    //GuaLot = txtGuaLot.Text.StringToDouble(),
                    //GuaStartPrice = txtGuaStartPrice.Text.StringToDouble(),
                    //GuaSl = txtGuaSl.Text.StringToInt(),
                    //GuaTp = txtGuaTp.Text.StringToInt()
                };
                string data = JsonConvert.SerializeObject(dto);
                await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.GuaBuy() + "?" + data, (res) => {

                });
            }

        }







        private async void txtGuaSell_ClickAsync(object sender, EventArgs e) {
            var result = ValidateGua();
            if (result) {
                var dto = new GuaModel() {
                    //GuaCount = txtGuaCount.Text.StringToInt(),
                    //GuaInterval = txtGuaInterval.Text.StringToInt(),
                    //GuaLot = txtGuaLot.Text.StringToDouble(),
                    //GuaStartPrice = txtGuaStartPrice.Text.StringToDouble(),
                    //GuaSl = txtGuaSl.Text.StringToInt(),
                    //GuaTp = txtGuaTp.Text.StringToInt()
                };
                string data = JsonConvert.SerializeObject(dto);
                await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.GuaSell() + "?" + data, (res) => {

                });
            }
        }


        private bool ValidateGua() {
            //if (string.IsNullOrWhiteSpace(txtGuaStartPrice.Text)) {
            //    MessageBox.Show("请输入开始挂单价格");
            //    return false;
            //}
            //if (string.IsNullOrWhiteSpace(txtGuaInterval.Text)) {
            //    MessageBox.Show("请输入挂单间隔");
            //    return false;
            //}
            //if (string.IsNullOrWhiteSpace(txtGuaLot.Text)) {
            //    MessageBox.Show("请输入挂单手数");
            //    return false;
            //}
            //if (string.IsNullOrWhiteSpace(txtGuaCount.Text)) {
            //    MessageBox.Show("请输入挂单数量");
            //    return false;
            //}
            //if (string.IsNullOrWhiteSpace(txtGuaTp.Text)) {
            //    MessageBox.Show("请输入挂单盈利点数");
            //    return false;
            //}

            //if (string.IsNullOrWhiteSpace(txtGuaSl.Text)) {
            //    MessageBox.Show("请输入挂单止损点数");
            //    return false;
            //}
            return true;
        }



        private void buttonExt8_Click_1(object sender, EventArgs e) {
            Action<AddPositionAgainstTrendModel> addPositionCallBack = (res) => {
                //mData.AddPositionAgainstTrend = res;
                //if (res.IsActive) {

                //} else {

                //}
            };
            //AddFormDialog form = new AddFormDialog(addPositionCallBack, mData.AddPositionAgainstTrend);
            //form.ShowDialog();

        }

        private void buttonExt6_Click(object sender, EventArgs e) {

            MessageBoxButtons mess = MessageBoxButtons.OKCancel;
            DialogResult dr = MessageBox.Show("是否退出面板？", "提示", mess);
            if (dr == DialogResult.OK) {
                InteractionHelper.Dispose();
                this.Close();
                this.Dispose();
                Application.Exit();
            }
        }

        private void btnAddStrage_Click(object sender, EventArgs e) {

        }

        private void buttonExt6_Click_2(object sender, EventArgs e) {

            Action<AddPositionAgainstTrendModel> callback = (res) => {
                StrategySummary.AddPositionAgainstTrend = res;
            };

            AddFormDialog addFormDialog = new AddFormDialog(callback, StrategySummary.AddPositionAgainstTrend);
            addFormDialog.ShowDialog();
        }

        private void buttonExt2_Click_2(object sender, EventArgs e) {
            OpenOrderDialog openOrderDialog = new OpenOrderDialog();
            openOrderDialog.ShowDialog();
        }
    }
}
