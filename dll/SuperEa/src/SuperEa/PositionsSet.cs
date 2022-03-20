using Common.Entities;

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
    public partial class PositionsSet : Form
    {
        private Data mData;
        private Action<Data> mCallBack;
        public PositionsSet(Data data, Action<Data> callBack)
        {
            mData = data;
            mCallBack = callBack;
            InitializeComponent();
        }

        public PositionsSet()
        {
            mData = new Data();
            InitializeComponent();
        }



        private void ucBtnExt1_BtnClick(object sender, EventArgs e)
        {

        }

        private void PositionsSet_Load(object sender, EventArgs e)
        {

        }

        private void ucBtnExt2_BtnClick(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}
