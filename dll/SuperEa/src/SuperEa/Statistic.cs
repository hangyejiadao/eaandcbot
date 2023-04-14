using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using Common;
using Common.Entities;
using Common.UserControls;

using HZH_Controls.Controls;

using Newtonsoft.Json;

namespace SuperEa {
    public partial class Statistic : Form {

        private readonly CancellationTokenSource tokenSource;
        private readonly CancellationToken token;
        public Statistic() {
            InitializeComponent();
            tokenSource = new CancellationTokenSource();
            token = tokenSource.Token;
        }


        private void Statistic_Load(object sender, System.EventArgs e) {
            MaximizeBox = false;
            DrawIndicatorData();
            int i = 0;
            try {
                var task = Task.Run(() => {
                    InteractionHelper.GetLog().Error("测试" + i);
                    while (true) {
                        if ((DateTime.Now.Minute == 30 && DateTime.Now.Second == 0) || (DateTime.Now.Minute == 0 && DateTime.Now.Second == 0)) {
                            if (!token.IsCancellationRequested) {
                                DrawIndicatorData();

                            }
                        }
                    }
                }, token);
            } catch (Exception ex) {
            }
        }


        private async void DrawIndicatorData() {

            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.GetIndicatorData(), (e) => {
                InteractionHelper.GetLog().Error(e);
                var data = JsonConvert.DeserializeObject<IndicatorStaticData[]>(e);
                Action action = () => {
                    this.ucDataGridView1.RowType = typeof(UCDataGridViewTreeRow);
                    List<DataGridViewColumnEntity> lstCulumns = new List<DataGridViewColumnEntity>();
                    lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.Label), HeadText = "名称", Width = 100, WidthType = SizeType.Absolute });
                    lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.ThirtyMinuteValue), HeadText = "30M", Width = 150, WidthType = SizeType.Absolute, CustomCellType = typeof(UserValueLabel) });
                    lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.HourValue), HeadText = "1H", Width = 150, WidthType = SizeType.Absolute, CustomCellType = typeof(UserValueLabel) });
                    lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.FourHourValue), HeadText = "4H", Width = 150, WidthType = SizeType.Absolute, CustomCellType = typeof(UserValueLabel) });
                    lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.DayValue), HeadText = "1D", Width = 150, WidthType = SizeType.Absolute, CustomCellType = typeof(UserValueLabel) });
                    this.ucDataGridView1.Columns = lstCulumns;
                    this.ucDataGridView1.IsShowCheckBox = false;
                    this.ucDataGridView1.DataSource = data;
                };

                //使用异步多线程更新
                if (this.InvokeRequired) {
                    //新建一个线程，线程里面调用拉姆达表达式，拉姆达表达式里面使用异步的形式调用委托，委托里面再修改控件的父级
                    new Thread(() => this.Invoke(action)).Start();
                } else {
                    action();
                }
            });
        }

        private void ucDataGridView1_Load(object sender, EventArgs e) {

        }


        protected override void OnFormClosed(FormClosedEventArgs e) {
            tokenSource.Cancel();
            tokenSource.Dispose();
            this.Dispose();

            base.OnFormClosed(e);
        }

        public void SetIndicatorData(string json)
        {
            var data = JsonConvert.DeserializeObject<IndicatorStaticData[]>(json);
            Action action = () => {
                this.ucDataGridView1.RowType = typeof(UCDataGridViewTreeRow);
                List<DataGridViewColumnEntity> lstCulumns = new List<DataGridViewColumnEntity>();
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.Label), HeadText = "名称", Width = 100, WidthType = SizeType.Absolute });
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.ThirtyMinuteValue), HeadText = "30M", Width = 150, WidthType = SizeType.Absolute, CustomCellType = typeof(UserValueLabel) });
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.HourValue), HeadText = "1H", Width = 150, WidthType = SizeType.Absolute, CustomCellType = typeof(UserValueLabel) });
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.FourHourValue), HeadText = "4H", Width = 150, WidthType = SizeType.Absolute, CustomCellType = typeof(UserValueLabel) });
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.DayValue), HeadText = "1D", Width = 150, WidthType = SizeType.Absolute, CustomCellType = typeof(UserValueLabel) });
                this.ucDataGridView1.Columns = lstCulumns;
                this.ucDataGridView1.IsShowCheckBox = false;
                this.ucDataGridView1.DataSource = data;
            };

            //使用异步多线程更新
            if (this.InvokeRequired)
            {
                //新建一个线程，线程里面调用拉姆达表达式，拉姆达表达式里面使用异步的形式调用委托，委托里面再修改控件的父级
                new Thread(() => this.Invoke(action)).Start();
            }
            else
            {
                action();
            }
        }
    }





}
