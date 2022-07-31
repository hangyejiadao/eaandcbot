using System;
using System.Windows.Forms;

using Common.Entities;
using Common.Helper;

namespace AddPosition {
    public partial class AddFormDialog : Form {
        private Action<AddPositionagainstTrendModel> _callBack;

        public AddFormDialog(Action<AddPositionagainstTrendModel> callback, AddPositionagainstTrendModel data) {
      
            _callBack = callback;
            InitializeComponent();
            this.ucSwitch1.Checked = data.IsActive;
            this.txtAddPositionCount.Text = data.AddPositionCount.ToString();
            this.txtAddPositionInterval.Text = data.AddPositionInterval.ToString();
        }
        public AddFormDialog() {
            InitializeComponent();
        }

        private void buttonExt1_Click(object sender, EventArgs e) {
            var model = new AddPositionagainstTrendModel() {
                AddPositionInterval = txtAddPositionInterval.Text.StringToInt(),
                AddPositionCount = txtAddPositionCount.Text.StringToInt(),
                IsActive = ucSwitch1.Checked
            };
            _callBack(model);
            this.Dispose();
            this.Close();
        }

        private void buttonExt2_Click(object sender, EventArgs e) {
            this.Dispose();
            this.Close();
        }
    }
}
