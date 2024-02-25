using Common.Entities;
using HZH_Controls.Controls;
using System.Drawing;
using System.Windows.Forms;

namespace Common.UserControls
{
    public partial class UserValueLabel : UserControl, IDataGridViewCustomCell
    {
        public UserValueLabel()
        {
            InitializeComponent();
        }

        public object DataSource { get; set; }

        public event DataGridViewRowCustomEventHandler RowCustomEvent;

        public void SetBindSource(object obj, int index)
        {
            if (obj != null && obj is IndicatorStaticData data)
            {
                DataSource = obj;
                this.label1.Text = data.FourHourValue;
                if (index == 1)
                {
                    this.label1.Text = data.ThirtyMinuteValue?.ToString() ?? "";

                }
                if (index == 2)
                {
                    this.label1.Text = data.HourValue?.ToString() ?? "";
                }
                if (index == 3)
                {
                    this.label1.Text = data.FourHourValue?.ToString() ?? "";
                }
                if (index == 4)
                {
                    this.label1.Text = data.DayValue?.ToString() ?? "";
                }
                if (data.Bulls[index - 1].HasValue)
                {
                    if (data.Bulls[index - 1].Value)
                    {
                        this.label1.BackColor = Color.Red;
                    }
                    else
                    {
                        this.label1.BackColor = Color.Green;
                    }
                }
                else
                {
                    this.label1.BackColor = Color.White;
                }
            }
        }

        protected override void OnPaint(PaintEventArgs pe)
        {
            base.OnPaint(pe);
        }
    }
}
