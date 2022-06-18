using System;
using System.Collections.Generic;
using System.Windows.Forms;

using Common;
using Common.Entities;
using Common.Helper;

using HZH_Controls.Controls;

using Newtonsoft.Json;

namespace SuperEa {
    public partial class Statistic : Form {
        public Statistic() {
            InitializeComponent();
        }

        private void Statistic_Load(object sender, System.EventArgs e) {
            MaximizeBox = false;
            DrawIndicatorData();
        }


        private async void DrawIndicatorData() {
            await InteractionHelper.Request(StringConsts.LocalHost() + InteractionHelper.GetPort(), StringConsts.GetIndicatorData(), (e) => {
                InteractionHelper.GetLog().Error(e);
                var data = JsonConvert.DeserializeObject<IndicatorStaticData[]>(e);


                this.ucDataGridView1.RowType = typeof(UCDataGridViewTreeRow);
                List<DataGridViewColumnEntity> lstCulumns = new List<DataGridViewColumnEntity>();
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.Label), HeadText = "名称", Width = 100, WidthType = SizeType.Absolute });
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.ThirtyMinuteValue), HeadText = "三十分钟", Width = 150, WidthType = SizeType.Absolute });
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.HourValue), HeadText = "小时候", Width = 150, WidthType = SizeType.Absolute });
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.FourHourMinuteValue), HeadText = "四小时", Width = 150, WidthType = SizeType.Absolute, Format = (a) => { return ((DateTime)a).ToString("yyyy-MM-dd"); } });
                lstCulumns.Add(new DataGridViewColumnEntity() { DataField = nameof(IndicatorStaticData.DayValue), HeadText = "日", Width = 150, WidthType = SizeType.Absolute, Format = (a) => { return ((int)a) == 0 ? "女" : "男"; } });
                this.ucDataGridView1.Columns = lstCulumns;
                this.ucDataGridView1.IsShowCheckBox = true;
                this.ucDataGridView1.DataSource = data;


            });
        }



    }
}
