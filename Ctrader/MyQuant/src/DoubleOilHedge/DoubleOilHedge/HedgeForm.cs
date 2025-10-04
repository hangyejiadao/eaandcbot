using cAlgo.API;

using DoubleOilHedge.Cusotmer;
using DoubleOilHedge.Helper;
using DoubleOilHedge.Models;

using Newtonsoft.Json;

using Application = System.Windows.Forms.Application;
using MessageBox = System.Windows.Forms.MessageBox;

namespace DoubleOilHedge {
    public partial class HedgeForm : Form {

        private readonly string _mainSymbol;
        private readonly string _slaveSymbol;
        private readonly Robot _robot;
        public HedgeStrategy _hedgeStrategy = new HedgeStrategy();

        public readonly Queue<EventParam> EventBus = new Queue<EventParam>();
        public HedgeForm(string mainSymbol, string slaveSymbiol, Robot robot) {

            _mainSymbol = mainSymbol;
            _slaveSymbol = slaveSymbiol;
            _robot = robot;
            //恢复参数
            var exists = Directory.Exists(StringConsts.DefaultRobotPath);
            if (exists) {
                string filePath = StringConsts.DefaultFile + StringConsts.DefaultFile;
                var existsfile = File.Exists(filePath);
                if (existsfile) {
                    var _json = File.ReadAllText(filePath);
                    _hedgeStrategy = JsonConvert.DeserializeObject<HedgeStrategy>(_json);

                }
            }
            InitializeComponent();
        }

        private void Form1_Load(object sender, EventArgs e) {
            this.StartPosition = FormStartPosition.CenterScreen;
            BeginInvoke(() => {
                lblMainSymbol.Text = _mainSymbol.ToString();
                lblSlaveSymbol.Text = _slaveSymbol.ToString();
                txtBuyRate.Text = "1";
                txtSellRate.Text = "1";
            });

        }
        public void UpdatePrice(double askPrice, double mainDib, double slaveAsk, double slaveBid, double Account, double ProfitTotal) {
            this.Invoke(() => {
                this.lblMainAsk.Text = askPrice.ToString();
                this.lblMainBid.Text = mainDib.ToString();
                this.lblSlaveAsk.Text = slaveAsk.ToString();
                this.lblSlaveBid.Text = slaveBid.ToString();
                AskDifference.Text = (askPrice - slaveAsk).ToString();
                BidDifference.Text = (mainDib - slaveBid).ToString();
                this.lblAccount.Text = Account.ToString();
                this.lblProfit.Text = ProfitTotal.ToString();
            });
        }



        private void button2_Click(object sender, EventArgs e) {
            Action<HedgeStrategy> callback = e => {
                _hedgeStrategy = e;
            };
            AgainstAddPosition _add = new AgainstAddPosition(_hedgeStrategy, callback);
            _add.ShowDialog();
        }

        private void button1_Click(object sender, EventArgs e) {
            //开仓面板
            Action<HedgeStrategy> callback = e => {
                _hedgeStrategy = e;
            };
            OpenCondition open = new OpenCondition(_hedgeStrategy, callback);
            open.ShowDialog();
        }

        private void button3_Click(object sender, EventArgs e) {

        }

        private void buttonExt1_Click(object sender, EventArgs e) {
            var json = JsonConvert.SerializeObject(_hedgeStrategy);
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

        private async void buttonExt2_Click(object sender, EventArgs e) {
            OpenFileDialog fileDialog = new OpenFileDialog();
            fileDialog.Multiselect = false;
            fileDialog.Title = "请选择文件";
            fileDialog.Filter = "所有文件(*.*)|*.*";
            if (fileDialog.ShowDialog() == DialogResult.OK) {
                string file = fileDialog.FileName;
                using (var stream = fileDialog.OpenFile()) {
                    StreamReader reader = new StreamReader(stream);
                    string text = await reader.ReadToEndAsync();
                    Console.WriteLine(text);
                    var jsonDe = JsonConvert.DeserializeObject<HedgeStrategy>(text);
                    _hedgeStrategy = jsonDe;
                    //Init(mData);
                }
                MessageBox.Show("已选择文件:" + file, "选择文件提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }


         
      

        private void buttonExt5_Click(object sender, EventArgs e) {
            //保存默认路径
            var path = StringConsts.DefaultRobotPath;
            var existsdefaultPath = Directory.Exists(path);
            if (!existsdefaultPath) {
                Directory.CreateDirectory(path);
            }
            var json = JsonConvert.SerializeObject(_hedgeStrategy);
            File.WriteAllText(path + StringConsts.DefaultFile, json);
            MessageBox.Show("保存默认数据成功");
        }

        private void button5_Click(object sender, EventArgs e) {
            float.TryParse(txtManualLot.Text, out var mannualLot);
            EventBus.Enqueue(new EventParam() {
                EventType = EventType.HedBuy,
                ManLot = mannualLot,
                TradeType = TradeType.Buy,
            });
        }

        private void button6_Click(object sender, EventArgs e) {
            float.TryParse(txtManualLot.Text, out var mannualLot);
            EventBus.Enqueue(new EventParam() {
                EventType = EventType.HedSell,
                TradeType = TradeType.Sell,
                ManLot = mannualLot
            });
        }

        private void button7_Click(object sender, EventArgs e) {
            EventBus.Enqueue(new EventParam() {
                EventType = EventType.CloseAll,
            });
        }
    }
}
