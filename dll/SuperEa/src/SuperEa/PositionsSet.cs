using Common;
using Common.Entities;
using Common.Helper;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SuperEa {
    public partial class PositionsSet : Form {
        private Data mData;
        private Action<Data> mCallBack;
        public PositionsSet(Data data, Action<Data> callBack) {
            mData = data;
            mCallBack = callBack;
            InitializeComponent();
        }

        public PositionsSet() {
            mData = new Data();
            InitializeComponent();
        }



        private async void ucBtnExt1_BtnClick(object sender, EventArgs e) {
            mData.PositionSet.IsFixedPosition = rbIsFixedPosition.Checked;
            mData.PositionSet.IsPercentage = rbIsPercentage.Checked;

            if (mData.PositionSet.IsPercentage) {
                mData.PositionSet.PercentageValue = txtPercentage.Text.StringToInt();
                if (txtPercentage.Text.IsNullOrWhiteSpace()) {
                    MessageBox.Show("请填写固定百分比");
                    return;
                }
                if (mData.PositionSet.PercentageValue > 10) {
                    MessageBox.Show("固定百分比不能大于10");
                }

            }

            if (mData.PositionSet.IsFixedPosition) {
                if (txtFixedPosition.Text.IsNullOrWhiteSpace()) {
                    MessageBox.Show("请填写固定仓位");
                    return;
                }
                ZmqHelper.Response("tcp://localhost:" + InteractionHelper.GetPort(), StringConsts.ACCOUNTBALANCE(), (res) => {
                    var position = res.StringToInt();
                    if (true) {

                    }
                });
                mData.PositionSet.FixedPositionValue = txtFixedPosition.Text.StringToInt();

            }


        }

        private void PositionsSet_Load(object sender, EventArgs e) {

        }

        private void ucBtnExt2_BtnClick(object sender, EventArgs e) {
            this.Close();
        }
    }
}
