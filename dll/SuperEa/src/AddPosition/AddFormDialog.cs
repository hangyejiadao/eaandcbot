using Common.Entities;
using Common.Helper;
using System;
using System.Windows.Forms;

namespace AddPosition
{
    public partial class AddFormDialog : Form
    {
        private Action<AddPositionAgainstTrendModel> _callBack;

        public AddFormDialog(Action<AddPositionAgainstTrendModel> callback, AddPositionAgainstTrendModel data)
        {

            _callBack = callback;
            InitializeComponent();
            this.isActive.Checked = data.IsActive;
            this.txtMaxAddCount.Text = data.MaxAddPositionCount.ToString();
            this.txtAddPositionInterval.Text = data.AddPositionInterval.ToString();
            this.txtStartPoint.Text = data.StartPoint.ToString();
        }
        public AddFormDialog()
        {
            InitializeComponent();
        }

        private void buttonExt1_Click(object sender, EventArgs e)
        {
            var model = new AddPositionAgainstTrendModel()
            {
                AddPositionInterval = txtAddPositionInterval.Text.StringToInt(),
                MaxAddPositionCount = txtMaxAddCount.Text.StringToInt(),
                StartPoint = txtStartPoint.Text.StringToInt(),
                IsActive = isActive.Checked
            };
            _callBack(model);
            this.Dispose();
            this.Close();
        }

        private void buttonExt2_Click(object sender, EventArgs e)
        {
            this.Dispose();
            this.Close();
        }

        private void AddFormDialog_Load(object sender, EventArgs e)
        {

        }
    }
}
