//+------------------------------------------------------------------+
//|                                             GoldTrendVF.mq5      |
//|                                                                  |
//|  黄金中长线因子 EA (v2.00 - 第二轮因子挖掘升级版)                 |
//|  因子来源: factor-mining 第二轮 19年 D1 & 16年 H4 样本内外验证   |
//|                                                                  |
//|  核心逻辑 (支持 D1 / H4):                                        |
//|    1) 风险调整动量 (IR_Mom): 窗口内收益均值/标准差*sqrt(N) > 0.25 |
//|    2) 趋势结构因子 (MA_Cross): SMA(50) > SMA(200) (可选组合/共振) |
//|    3) 波动率上限门控 (VolGate): ATR(14)/Close < 上限 (及滚动分位) |
//|    4) 仅做多 + 高波避险空仓架构 (规避黄金空头腿负 Alpha 与负Swap) |
//+------------------------------------------------------------------+
#property version   "2.00"
#property strict
#property description "黄金中长线因子 EA v2.0: 风险调整动量(IR_Mom) + 双均线结构 + ATR%波动率门控"
#property description "经 2007-2026 完整 D1 与 2010-2026 H4 样本内外及扣隔夜 Swap 验证"

#include "GoldTrendVF_Logic.mqh"

/// @brief EA 初始化入口事件，由终端在加载图表或修改参数时触发，委托应用层创建指标句柄。
/// @return 初始化成功返回 INIT_SUCCEEDED，失败返回 INIT_FAILED。
int OnInit()
{
   return(GFV_Init());
}

/// @brief EA 反初始化入口事件，由终端在移除 EA、切换周期或关闭终端时触发，释放全部指标句柄。
/// @param reason 终端传入的卸载原因代码。
void OnDeinit(const int reason)
{
   GFV_Deinit(reason);
}

/// @brief 报价到达事件，由终端在收到新报价时触发，仅在工作周期新 K 线生成时读取已收盘数据并执行交易决策。
void OnTick()
{
   GFV_OnTick();
}
//+------------------------------------------------------------------+
