using Common.Entities;
using Common.Helper;
using MtApi5;
using System;
using System.Linq;
using System.Windows.Forms;

namespace SuperEa
{
    public partial class AvergeLine : Form
    {
        private Strategy mData;
        private Action<Strategy> mCallback;
        public AvergeLine()
        {
            MaximizeBox = false;
            InitializeComponent();
            mData = new Strategy();
        }

        public AvergeLine(Strategy data, Action<Strategy> callback)
        {
            MaximizeBox = false;
            mData = data;
            mCallback = callback;
            InitializeComponent();
        }

        private void ucBtnsGroup1_Load(object sender, System.EventArgs e)
        {

        }

        private void buttonExt2_Click(object sender, System.EventArgs e)
        {
            this.Close();
        }

        private void buttonExt1_Click(object sender, System.EventArgs e)
        {
            ValidateCross1();
            ValidateCross2();
            ValidateArrage();
            ValidateArrage1();
            if (mCallback != null)
            {
                mCallback.Invoke(mData);
            }
            this.Close();
        }

        private void ValidateArrage()
        {
            var maArrange = new MaArrangeEntity();
            maArrange.IsActive = isMaArrage.Checked;
            if (isMaArrage.Checked)
            {
                if (string.IsNullOrWhiteSpace(txtMaArrangeShortPeriod.Text))
                {
                    MessageBox.Show("请填写短周期");
                    return;
                }
                if (string.IsNullOrWhiteSpace(txtMaArrageMiddlePeriod.Text))
                {
                    MessageBox.Show("请填写三均线排列中周期");
                    return;
                }
                if (string.IsNullOrWhiteSpace(txtMaArrageLongPeriod.Text))
                {
                    MessageBox.Show("请填写三均线排列长周期");
                    return;
                }
                if (string.IsNullOrWhiteSpace(txtMaArrageShift.Text))
                {
                    MessageBox.Show("请填写三均线转换");
                    return;
                }

                var shortPeriod = txtMaArrangeShortPeriod.Text.StringToInt();
                var middlePeriod = txtMaArrageMiddlePeriod.Text.StringToInt();
                var longPeriod = txtMaArrageLongPeriod.Text.StringToInt();
                if (shortPeriod >= middlePeriod)
                {
                    MessageBox.Show("短周期必须小于中周期");
                    return;
                }
                if (longPeriod <= middlePeriod)
                {
                    MessageBox.Show("长周期必须大于中周期");
                    return;
                }
                maArrange.ShortMaPeriod = shortPeriod;
                maArrange.MiddleMaPeriod = middlePeriod;
                maArrange.LongMaPeriod = longPeriod;
                maArrange.MaShift = txtMaArrageShift.Text.StringToInt();
                maArrange.Time = cbxMaArrageTime.SelectedValue.ToString().StringToEnum<ENUM_TIMEFRAMES>();
                maArrange.AppliedPrice = cbxMaPrice.SelectedValue.ToString().StringToEnum<ENUM_APPLIED_PRICE>();
                maArrange.MaMethod = cbxMaArrageMethod.SelectedValue.ToString().StringToEnum<ENUM_MA_METHOD>();
            }

            mData.MaArrangeEntity[0] = maArrange;
        }
        private void ValidateArrage1()
        {
            var maArrange = new MaArrangeEntity();
            maArrange.IsActive = isMaArrage1.Checked;
            if (isMaArrage1.Checked)
            {
                if (string.IsNullOrWhiteSpace(txtMaArrangeShortPeriod1.Text))
                {
                    MessageBox.Show("请填写短周期");
                    return;
                }
                if (string.IsNullOrWhiteSpace(txtMaArrageMiddlePeriod1.Text))
                {
                    MessageBox.Show("请填写三均线排列中周期");
                    return;
                }
                if (string.IsNullOrWhiteSpace(txtMaArrageLongPeriod1.Text))
                {
                    MessageBox.Show("请填写三均线排列长周期");
                    return;
                }
                if (string.IsNullOrWhiteSpace(txtMaArrageShift1.Text))
                {
                    MessageBox.Show("请填写三均线转换");
                    return;
                }

                var shortPeriod = txtMaArrangeShortPeriod1.Text.StringToInt();
                var middlePeriod = txtMaArrageMiddlePeriod1.Text.StringToInt();
                var longPeriod = txtMaArrageLongPeriod1.Text.StringToInt();
                if (shortPeriod >= middlePeriod)
                {
                    MessageBox.Show("短周期必须小于中周期");
                    return;
                }
                if (longPeriod <= middlePeriod)
                {
                    MessageBox.Show("长周期必须大于中周期");
                    return;
                }
                maArrange.ShortMaPeriod = shortPeriod;
                maArrange.MiddleMaPeriod = middlePeriod;
                maArrange.LongMaPeriod = longPeriod;
                maArrange.MaShift = txtMaArrageShift1.Text.StringToInt();
                maArrange.Time = cbxMaArrageTime1.SelectedValue.ToString().StringToEnum<ENUM_TIMEFRAMES>();
                maArrange.AppliedPrice = cbxMaPrice1.SelectedValue.ToString().StringToEnum<ENUM_APPLIED_PRICE>();
                maArrange.MaMethod = cbxMaArrageMethod1.SelectedValue.ToString().StringToEnum<ENUM_MA_METHOD>();
            }

            mData.MaArrangeEntity[1] = maArrange;
        }
        private void ValidateCross1()
        {
            var macrossEntity = new MaCrossEntity();
            macrossEntity.IsActive = isDoubleMaCross1.Checked;
            if (isDoubleMaCross1.Checked)
            {
                if (string.IsNullOrEmpty(txtMaCrossShortPeriod.Text))
                {
                    MessageBox.Show("请填写短周期");
                    return;
                }
                if (string.IsNullOrWhiteSpace(txtMaCrossLongPeriod.Text))
                {
                    MessageBox.Show("请填写长周期");
                    return;
                }
                int shortPeriod = txtMaCrossShortPeriod.Text.StringToInt();
                int longPeriod = txtMaCrossLongPeriod.Text.StringToInt();
                if (shortPeriod > longPeriod)
                {
                    MessageBox.Show("短周期必须小于长周期");
                    return;
                }

                if (string.IsNullOrWhiteSpace(maShiftMa1.Text))
                {
                    MessageBox.Show("请填写转换");
                    return;
                }
                macrossEntity.ShortMaPeriod = shortPeriod;
                macrossEntity.LongMaPeriod = longPeriod;
                macrossEntity.MaShift = maShiftMa1.Text.StringToInt();
                macrossEntity.Time = cbxMaCrossTime.SelectedValue.ToString().StringToEnum<ENUM_TIMEFRAMES>();
                macrossEntity.MaMethod = cbxMaCrossMethod.SelectedValue.ToString().StringToEnum<ENUM_MA_METHOD>();
                macrossEntity.AppliedPrice = cbxDoubleMaCrossApplyPrice.SelectedValue.ToString().StringToEnum<ENUM_APPLIED_PRICE>();
            }
            mData.MaCrossEntity[0] = macrossEntity;
        }
        private void ValidateCross2()
        {
            var macrossEntity = new MaCrossEntity();
            macrossEntity.IsActive = MaCrossIsActive1.Checked;
            if (MaCrossIsActive1.Checked)
            {
                if (string.IsNullOrEmpty(txtMaCrossShortPeriod1.Text))
                {
                    MessageBox.Show("请填写短周期");
                    return;
                }
                if (string.IsNullOrWhiteSpace(txtMaCrossLongPeriod1.Text))
                {
                    MessageBox.Show("请填写长周期");
                    return;
                }
                int shortPeriod = txtMaCrossShortPeriod1.Text.StringToInt();
                int longPeriod = txtMaCrossLongPeriod1.Text.StringToInt();
                if (shortPeriod > longPeriod)
                {
                    MessageBox.Show("短周期必须小于长周期");
                    return;
                }

                if (string.IsNullOrWhiteSpace(txtMaCrossShift1.Text))
                {
                    MessageBox.Show("请填写转换");
                    return;
                }
                macrossEntity.ShortMaPeriod = shortPeriod;
                macrossEntity.LongMaPeriod = longPeriod;
                macrossEntity.MaShift = txtMaCrossShift1.Text.StringToInt();
                macrossEntity.Time = cbxMaCrossTime1.SelectedValue.ToString().StringToEnum<ENUM_TIMEFRAMES>();
                macrossEntity.MaMethod = cbxMaCrossMethod1.SelectedValue.ToString().StringToEnum<ENUM_MA_METHOD>();
                macrossEntity.AppliedPrice = cbxDoubleMaCrossApplyPrice1.SelectedValue.ToString().StringToEnum<ENUM_APPLIED_PRICE>();
            }
            mData.MaCrossEntity[1] = macrossEntity;
        }

        private void AvergeLine_Load(object sender, System.EventArgs e)
        {
            var time = EnumHelper.ConverEnumToKeyPair(typeof(ENUM_TIMEFRAMES)).ToList();
            var prices = EnumHelper.ConverEnumToKeyPair(typeof(ENUM_APPLIED_PRICE)).ToList();
            var methods = EnumHelper.ConverEnumToKeyPair(typeof(ENUM_MA_METHOD)).ToList();

            #region 均线交叉1
            var maCross = mData.MaCrossEntity[0];
            cbxMaCrossTime.Source = time;
            cbxMaCrossTime.SelectedValue = ((int)maCross.Time).ToString();
            cbxMaCrossTime.BoxStyle = ComboBoxStyle.DropDownList;


            cbxMaCrossMethod.Source = methods;
            cbxMaCrossMethod.SelectedValue = ((int)maCross.MaMethod).ToString();
            cbxMaCrossMethod.BoxStyle = ComboBoxStyle.DropDownList;



            cbxDoubleMaCrossApplyPrice.Source = prices;
            cbxDoubleMaCrossApplyPrice.SelectedValue = ((int)maCross.AppliedPrice).ToString();
            cbxDoubleMaCrossApplyPrice.BoxStyle = ComboBoxStyle.DropDownList;




            isDoubleMaCross1.Checked = maCross.IsActive;
            txtMaCrossShortPeriod.InputType = HZH_Controls.TextInputType.Number;
            txtMaCrossShortPeriod.Text = maCross.ShortMaPeriod.ToString();

            txtMaCrossLongPeriod.Text = maCross.LongMaPeriod.ToString();
            txtMaCrossLongPeriod.InputType = HZH_Controls.TextInputType.Number;
            maShiftMa1.Text = maCross.MaShift.ToString();




            #endregion
            #region 均线交叉2

            var maCross1 = mData.MaCrossEntity[1];
            cbxMaCrossTime1.Source = time;
            cbxMaCrossTime1.SelectedValue = ((int)maCross1.Time).ToString();
            cbxMaCrossTime1.BoxStyle = ComboBoxStyle.DropDownList;


            cbxMaCrossMethod1.Source = methods;
            cbxMaCrossMethod1.SelectedValue = ((int)maCross1.MaMethod).ToString();
            cbxMaCrossMethod1.BoxStyle = ComboBoxStyle.DropDownList;



            cbxDoubleMaCrossApplyPrice1.Source = prices;
            cbxDoubleMaCrossApplyPrice1.SelectedValue = ((int)maCross1.AppliedPrice).ToString();
            cbxDoubleMaCrossApplyPrice1.BoxStyle = ComboBoxStyle.DropDownList;


            MaCrossIsActive1.Checked = maCross1.IsActive;
            txtMaCrossShortPeriod1.Text = maCross1.ShortMaPeriod.ToString();
            txtMaCrossLongPeriod1.Text = maCross1.LongMaPeriod.ToString();

            txtMaCrossShortPeriod1.InputType = HZH_Controls.TextInputType.Number;
            txtMaCrossLongPeriod1.InputType = HZH_Controls.TextInputType.Number;



            txtMaCrossShortPeriod1.Text = maCross1.ShortMaPeriod.ToString();
            txtMaCrossLongPeriod1.Text = maCross1.LongMaPeriod.ToString();
            txtMaCrossShift1.Text = maCross1.MaShift.ToString();

            #endregion




            #region 均线排列1

            var maArrage = mData.MaArrangeEntity[0];
            cbxMaArrageTime.Source = time;
            cbxMaArrageTime.SelectedValue = ((int)maArrage.Time).ToString();
            cbxMaArrageTime.BoxStyle = ComboBoxStyle.DropDownList;


            cbxMaArrageMethod.Source = methods;
            cbxMaArrageMethod.SelectedValue = ((int)maArrage.MaMethod).ToString();
            cbxMaArrageMethod.BoxStyle = ComboBoxStyle.DropDownList;



            cbxMaPrice.Source = prices;
            cbxMaPrice.SelectedValue = ((int)maArrage.AppliedPrice).ToString();
            cbxMaPrice.BoxStyle = ComboBoxStyle.DropDownList;

            txtMaArrangeShortPeriod.Text = maArrage.ShortMaPeriod.ToString();
            txtMaArrageMiddlePeriod.Text = maArrage.MiddleMaPeriod.ToString();
            txtMaArrageLongPeriod.Text = maArrage.LongMaPeriod.ToString();
            txtMaArrageShift.Text = maArrage.MaShift.ToString();

            txtMaArrangeShortPeriod.InputType = HZH_Controls.TextInputType.Number;
            isMaArrage.Checked = maArrage.IsActive;


            #endregion


            #region 均线排列2
            var maArrage1 = mData.MaArrangeEntity[1];
            cbxMaArrageTime1.Source = time;
            cbxMaArrageTime1.SelectedValue = ((int)maArrage1.Time).ToString();
            cbxMaArrageTime1.BoxStyle = ComboBoxStyle.DropDownList;


            cbxMaArrageMethod1.Source = methods;
            cbxMaArrageMethod1.SelectedValue = ((int)maArrage1.MaMethod).ToString();
            cbxMaArrageMethod1.BoxStyle = ComboBoxStyle.DropDownList;



            cbxMaPrice1.Source = prices;
            cbxMaPrice1.SelectedValue = ((int)maArrage1.AppliedPrice).ToString();
            cbxMaPrice1.BoxStyle = ComboBoxStyle.DropDownList;


            txtMaArrangeShortPeriod1.Text = maArrage1.ShortMaPeriod.ToString();
            txtMaArrageMiddlePeriod1.Text = maArrage1.MiddleMaPeriod.ToString();
            txtMaArrageLongPeriod1.Text = maArrage1.LongMaPeriod.ToString();
            txtMaArrageShift1.Text = maArrage1.MaShift.ToString();
            isMaArrage1.Checked = maArrage1.IsActive;
            #endregion



        }

    }
}
