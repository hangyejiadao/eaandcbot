using Algrithms;

using DoubleOilHedge.Helper;
using DoubleOilHedge.Models;

namespace DoubleOilHedge.Cusotmer {
    public partial class AgainstAddPosition : Form {
        private readonly HedgeStrategy _hedgeStrategy;
        private readonly Action<HedgeStrategy> _callback;
        public AgainstAddPosition(HedgeStrategy hedgeStrategy, Action<HedgeStrategy> callback) {
            _callback = callback;
            _hedgeStrategy = hedgeStrategy;
            InitializeComponent();

            this.StartPosition = FormStartPosition.CenterScreen;
            this.comboBox1.DropDownStyle = ComboBoxStyle.DropDownList;
            var enumselects = EnumHelper.GetDesc(typeof(AddPositionTypeEnum));
            this.comboBox1.DataSource = enumselects;
            var _source1 = _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.AddPosition.AddPositionType;
            this.comboBox1.ValueMember = "Value";
            this.comboBox1.DisplayMember = "Desc";
            this.comboBox1.SelectedValue = (int)_source1;
            this.comboBox2.DropDownStyle = ComboBoxStyle.DropDownList;

            var source2 = (int)_hedgeStrategy.AddPositionStrategy.ExpandReducePosition.AddPosition.AddPositionType;
            var enumselectsA = EnumHelper.GetDesc(typeof(AddPositionTypeEnum));
            this.comboBox2.DataSource = enumselectsA;
            this.comboBox2.ValueMember = "Value";
            this.comboBox2.DisplayMember = "Desc";
            comboBox2.SelectedValue = (int)source2;

            textBox1.Text = _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.BaseValue.ToString();
            textBox2.Text = _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.ExpandValue.ToString();
            textBoxEx3.Text = _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.AddPosition.FirstOrLastMultipleValue.ToString();
            this.switchButtonExt1.Checked = _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.IsActive;
            this.switchButtonExt2.Checked = _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.MainTradeType == cAlgo.API.TradeType.Buy;
            this.switchButtonExt3.Checked = _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.SlaveTradeType == cAlgo.API.TradeType.Buy;
            this.textBoxEx1.Text = _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.MaxLayer.ToString();
            this.textBoxEx2.Text = _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.MaxLot.ToString();


            switchButtonExt6.Checked = _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.IsActive;

            textBox4.Text = _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.BaseValue.ToString();
            textBox3.Text = _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.ExpandValue.ToString();
            textBoxEx4.Text = _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.AddPosition.FirstOrLastMultipleValue.ToString();


            textBoxEx6.Text = _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.MaxLayer.ToString();
            textBoxEx5.Text = _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.MaxLot.ToString();
            switchButtonExt5.Checked = _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.MainTradeType == cAlgo.API.TradeType.Buy;
            switchButtonExt4.Checked = _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.SlaveTradeType == cAlgo.API.TradeType.Buy;


        }

        private void AddPosition_Load(object sender, EventArgs e) {
        }



        private void textBox1_TextChanged(object sender, EventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.BaseValue = double.Parse(textBox1.Text);

        }

        private void textBox2_TextChanged(object sender, EventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.ExpandValue = double.Parse(textBox2.Text);

        }

        private void textBoxEx3_TextChanged(object sender, EventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.AddPosition.FirstOrLastMultipleValue = textBoxEx3.Text.GetDouble();
        }

        private void switchButtonExt1_CheckedChanged(object sender, UI.hml.控件.SwitchButtonExt.CheckedChangedEventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.IsActive = this.switchButtonExt1.Checked;

        }

        private void buttonExt1_Click(object sender, EventArgs e) {
            _callback?.Invoke(_hedgeStrategy);
            this.Close();
        }

        private void buttonExt2_Click(object sender, EventArgs e) {
            this.Close();
        }

        private void switchButtonExt2_CheckedChanged(object sender, UI.hml.控件.SwitchButtonExt.CheckedChangedEventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.MainTradeType = this.switchButtonExt2.Checked ? cAlgo.API.TradeType.Buy : cAlgo.API.TradeType.Sell;
        }

        private void switchButtonExt3_CheckedChanged(object sender, UI.hml.控件.SwitchButtonExt.CheckedChangedEventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.SlaveTradeType = this.switchButtonExt3.Checked ? cAlgo.API.TradeType.Buy : cAlgo.API.TradeType.Sell;
        }

        private void textBoxEx1_TextChanged(object sender, EventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.MaxLayer = this.textBoxEx1.Text.GetInt();
        }

        private void textBoxEx2_TextChanged(object sender, EventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.MaxLot = this.textBoxEx2.Text.GetFloat();
        }

        private void comboBox1_SelectedValueChanged(object sender, EventArgs e) {

            if (this.comboBox1.SelectedValue is int objA) {
                var _addPositionType = (AddPositionTypeEnum)(objA);
                _hedgeStrategy.AddPositionStrategy.ExpandAddPosition.AddPosition.AddPositionType = _addPositionType;
            }
        }

        private void switchButtonExt6_CheckedChanged(object sender, UI.hml.控件.SwitchButtonExt.CheckedChangedEventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.IsActive = switchButtonExt6.Checked;
        }

        private void textBox4_TextChanged(object sender, EventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.BaseValue = textBox4.Text.GetDouble();
        }

        private void textBox3_TextChanged(object sender, EventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.ExpandValue = textBox3.Text.GetDouble();
        }

        private void textBoxEx4_TextChanged(object sender, EventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.AddPosition.FirstOrLastMultipleValue = textBoxEx4.Text.GetDouble();
        }


        private void comboBox2_SelectedIndexChanged(object sender, EventArgs e) {
            {

                if (comboBox2.SelectedValue is int obA) {
                    _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.AddPosition.AddPositionType = (AddPositionTypeEnum)obA;
                }

            }
        }

        private void textBoxEx6_TextChanged(object sender, EventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.MaxLayer = textBoxEx6.Text.GetInt();
        }

        private void textBoxEx5_TextChanged(object sender, EventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.MaxLot = textBoxEx5.Text.GetFloat();
        }

        private void switchButtonExt5_CheckedChanged(object sender, UI.hml.控件.SwitchButtonExt.CheckedChangedEventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.MainTradeType = switchButtonExt5.Checked ? cAlgo.API.TradeType.Buy : cAlgo.API.TradeType.Sell;
        }

        private void switchButtonExt4_CheckedChanged(object sender, UI.hml.控件.SwitchButtonExt.CheckedChangedEventArgs e) {
            _hedgeStrategy.AddPositionStrategy.ExpandReducePosition.SlaveTradeType = switchButtonExt4.Checked ? cAlgo.API.TradeType.Buy : cAlgo.API.TradeType.Sell;
        }
    }
}
