using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using Common;
using Common.Entities;
using Common.Share.Model.Enums;

using Newtonsoft.Json;

namespace SuperEa {
    public partial class DrawLineDialog : Form {
        private Strategy mData;
        private Action<Strategy> call;
        public DrawLineDialog(Strategy _data, Action<Strategy> _call) {
            InitializeComponent();
            mData = _data;
            call = _call;
        }
        /// <summary>
        /// 上实破多单
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void btnMoveAverage_ClickAsync(object sender, System.EventArgs e) {
            var json = JsonConvert.SerializeObject(new LineDto() {
                StrategyId = mData.Id.ToString()
            });
            await InteractionHelper.Request("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.UpBreakBuy() + "?" + json, (res) => {
                Console.WriteLine(res);
                MessageBox.Show(res);
                mData.LineEntity.UpBreakBuy = res;
                ExecuteCallBack();
            });
        }





        public void ExecuteCallBack() {
            if (call != null) {

                //使用异步多线程更新
                if (this.InvokeRequired) {
                    //新建一个线程，线程里面调用拉姆达表达式，拉姆达表达式里面使用异步的形式调用委托，委托里面再修改控件的父级
                    new Thread(() => this.Invoke(call,mData)).Start();
                } else {
                    call(mData);
                }

                 
             }
        }


        /// <summary>
        ///下实破空单
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void btnLine_Click(object sender, System.EventArgs e) {
            var json = JsonConvert.SerializeObject(new LineDto() {
                StrategyId = mData.Id.ToString()
            });
            await InteractionHelper.Request("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.DownBreakSell() + "?" + json, (res) => {
                mData.LineEntity.DownBreakSell = res;
                ExecuteCallBack();
            });
        }


        /// <summary>
        /// 上虚破空单
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void buttonExt4_Click(object sender, System.EventArgs e) {
            var json = JsonConvert.SerializeObject(new LineDto() {
                StrategyId = mData.Id.ToString()
            });
            await InteractionHelper.Request("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.UpVirtualBreakSell() + "?" + json, (res) => {
                mData.LineEntity.DownBreakSell = res;
                ExecuteCallBack();
            });
        }

        private async void buttonExt3_Click(object sender, System.EventArgs e) {
            var json = JsonConvert.SerializeObject(new LineDto() {
                StrategyId = mData.Id.ToString()
            });
            await InteractionHelper.Request("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.DownVirtualBreakBuy() + "?" + json, (res) => {
                mData.LineEntity.DownBreakSell = res;
                ExecuteCallBack();
            });
        }
        /// <summary>
        /// 上实破多单
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void buttonExt6_Click(object sender, System.EventArgs e) {
            //GuiEventSys.Equeue(new Common.Share.Model.GuiEvent() {
            //    form_name = this.Text,
            //    id = BtnEnum.UpRealBeakTrendLineBuy,
            //    el_name = buttonExt6.Text,
            //    sparam = JsonConvert.SerializeObject(mData)
            //});
            var json = JsonConvert.SerializeObject(new LineDto() {
                StrategyId = mData.Id.ToString()
            });
            await InteractionHelper.Request("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.UpRealBeakTrendLineBuy() + "?" + json, (res) => {
                mData.LineEntity.UpRealBeakTrendLineBuy = res;
                ExecuteCallBack();
            });
        }

        /// <summary>
        /// 下识破空单
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void buttonExt5_ClickAsync(object sender, System.EventArgs e) {
            var json = JsonConvert.SerializeObject(new LineDto() {
                StrategyId = mData.Id.ToString()
            });
            await InteractionHelper.Request("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.DownRealBreakTrendLineSell() + "?" + json, (res) => {
                mData.LineEntity.DownRealBreakTrendLineSell = res;
                ExecuteCallBack();
            });
        }
        /// <summary>
        /// 上虚破空单
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void buttonExt2_ClickAsync(object sender, System.EventArgs e) {
            var json = JsonConvert.SerializeObject(new LineDto() {
                StrategyId = mData.Id.ToString()
            });
            await InteractionHelper.Request("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.UpVirtualBreakTrendLineSell() + "?" + json, (res) => {
                mData.LineEntity.UpVirtualBreakTrendLineSell = res;
                ExecuteCallBack();
            });
        }

        private async void buttonExt1_Click(object sender, System.EventArgs e) {
            var json = JsonConvert.SerializeObject(new LineDto() {
                StrategyId = mData.Id.ToString()
            });
            await InteractionHelper.Request("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.DownVirtualBreakTrendLineBuy() + "?" + json, (res) => {
                mData.LineEntity.DownVirtualBreakTrendLineBuy = res;
                ExecuteCallBack();
            });
        }

        private void DrawLineDialog_Load(object sender, System.EventArgs e) {
            MaximizeBox = false;
        }

        private void groupPanelExt2_Click(object sender, System.EventArgs e) {

        }


    }

    public class LineDto {
        public string StrategyId { get; set; }
    }
}
