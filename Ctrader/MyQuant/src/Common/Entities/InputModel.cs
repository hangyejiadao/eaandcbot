using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Entities {
    public struct InputModel {
        public int Port { get; set; }//端口
        public int Magic { get; set; } //魔术码
        public bool IsCheckOrder { get; set; } //检查订单是否重仓
        public bool IsCheckOrderSource { get; set; } //检查是否是手工单
        public bool IsCheckPrice { get; set; } //每隔多长时间报价
        public string Minutes { get; set; } //每小时多少分钟开始通知价格 逗号隔开
        public string hookUrl { get; set; } //通知api Url地址
        public bool IsNotifyProfitAndLoss { get; set; }//是否通知盈利或者亏损
        public double Rate { get; set; }
        public string Profit { get; set; }
        public string LossPoint { get; set; }
        public string vxName { get; set; }
        public bool isLimitPositionSum { get; set; }
        public int maxPositionSumPercent { get; set; }//最大仓位百分比
        public bool IsAutoAddSl { get; set; } //如果没有止损自动加上止损
        public bool IsLimitSl { get; set; } //限制止损(最大止损不能超过1500点)
        public int MaxSlPoint { get; set; } //止损点数
        public bool IsAutoSetTp { get; set; }//是否自动设置止盈
        public long AutoTpPoint { get; set; }//自动止盈点数

    }
}
