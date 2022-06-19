using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using Common;
using Common.Entities;
using Common.Helper;

using HZH_Controls.Controls;

using Newtonsoft.Json;

namespace SuperEa {
    public partial class Statistic : Form {

        private readonly CancellationTokenSource tokenSource ;
        private readonly CancellationToken token;
        public Statistic() {
            InitializeComponent();
            tokenSource=new CancellationTokenSource();
            token = tokenSource.Token;
        }


        private void Statistic_Load(object sender, System.EventArgs e) {
            MaximizeBox = false;
            DrawIndicatorData();
            int i = 0;
            try {
                var task = Task.Run(() => {

                    InteractionHelper.GetLog().Error("测试" + i);
                    //  if (DateTime.Now.Minute == 30 || DateTime.Now.Minute == 0) {
                    while (true) {
                        if (!token.IsCancellationRequested) {
                            DrawIndicatorData();
                            MessageBox.Show("asdfdsf");
                        }
                    }
                    // }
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
                    lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.ThirtyMinuteValue), HeadText = "30M", Width = 150, WidthType = SizeType.Absolute });
                    lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.HourValue), HeadText = "1H", Width = 150, WidthType = SizeType.Absolute });
                    lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.FourHourMinuteValue), HeadText = "4H", Width = 150, WidthType = SizeType.Absolute });
                    lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.DayValue), HeadText = "1D", Width = 150, WidthType = SizeType.Absolute });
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
    }



    public class UCTestGridTable_CustomCellIcon : UserControl, HZH_Controls.Controls.IDataGridViewCustomCell {
        public UCTestGridTable_CustomCellIcon() {
            InitializeComponent();
        }
        private IndicatorStaticData m_object = null;
        public object DataSource {
            get {
                return m_object;
            }
        }
        public void SetBindSource(object obj) {
            if (obj is IndicatorStaticData) {
                m_object = (IndicatorStaticData)obj;
                //this.BackColor = Color.Green;
                this.ForeColor = Color.Green;
            }
        }
        /// <summary> 
        /// 必需的设计器变量。
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary> 
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing) {
            if (disposing && (components != null)) {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region 组件设计器生成的代码

        /// <summary> 
        /// 设计器支持所需的方法 - 不要
        /// 使用代码编辑器修改此方法的内容。
        /// </summary>
        private void InitializeComponent() {
            this.SuspendLayout();
            // 
            // UCTestGridTable_CustomCellIcon
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Center;
            //this.Name = "UCTestGridTable_CustomCellIcon";
            //this.Size = new System.Drawing.Size(28, 28);
            this.ResumeLayout(false);

        }

        #endregion

        public event HZH_Controls.Controls.DataGridViewRowCustomEventHandler RowCustomEvent;
    }


}
