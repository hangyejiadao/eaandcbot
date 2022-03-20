using Common.Entities;
using Common.Helper;

using MtApi5;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SuperEa
{
    public partial class Macd : Form
    {
        private Data mData;

        private Action<Data> callBack;

        public Macd(Data _data, Action<Data> _callBack)
        {
            mData = _data;
            callBack = _callBack;
            InitializeComponent();
        }



        public Macd()
        {
            InitializeComponent();
        }

        private void Macd_Load(object sender, EventArgs e)
        {

        }

        private void btnCancle_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void buttonExt1_Click(object sender, EventArgs e)
        {
            #region macd交叉
            MacdCross1();

            #endregion




            #region macd交叉


            #endregion

            #region macd0轴


            #endregion

            #region macd0轴


            #endregion
            if (callBack != null)
            {
                callBack.Invoke(mData);
            }
        }
        void MacdCross1()
        {
            var macdEntity = mData.MacdCrossEntities[0];
            macdEntity.IsActive = isMacdCrossActive.Checked;
            if (macdEntity.IsActive)
            {
                if ( txtSlowEmaPeriod.InputText.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写Macd交叉1慢速EMA");
                }
                else macdEntity.SLOW_EMA_PERIOD = txtSlowEmaPeriod.InputText.StringToInt();

                if (txtFastEmaPeriod.InputText.IsNullOrWhiteSpace())
                {
                    MessageBox.Show("请填写Macd交叉1快速EMA");
                }
                else macdEntity.Fast_EMA_PERIOD = txtFastEmaPeriod.InputText.StringToInt();

                if (txtSignalPeriod.InputText.IsNullOrWhiteSpace())
                { 
                    MessageBox.Show("请填写Macd交叉1  Macd SMA");
                }
                else macdEntity.MACD_SMA = txtSignalPeriod.InputText.StringToInt(); 
                macdEntity.Applied_Price = cbxMacdApplyPrice.SelectedValue.ToString().StringToEnum<ENUM_APPLIED_PRICE>();
            }

        }

        void MacdCross2()
        {

        }

        void MacdZero()
        {

        }

        void MacdZero1()
        {

        }
    }
}
