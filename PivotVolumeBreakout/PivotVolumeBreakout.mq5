//+------------------------------------------------------------------+
//| PivotVolumeBreakout.mq5                                          |
//| 拐点突破 + 成交量放量 EA（按用户 M30 黄金截图思路落实）          |
//|                                                                  |
//| 核心逻辑：                                                       |
//| 1. 拐点 = 分形摆动高/低点（左右各 N 根 K 线确认）                |
//| 2. 收盘价突破最近拐点高点做多、跌破拐点低点做空（须新鲜穿越）    |
//| 3. 突破当根 K 线成交量须放量：>= 均量 × 倍数                     |
//| 4. 同一时间只持一单，同一拐点只交易一次                          |
//| 5. ATR 止损（带上下限钳制）+ 盈亏比止盈，不马丁、不补仓          |
//+------------------------------------------------------------------+
#property strict
#property version   "1.00"
#property description "拐点突破+放量确认 EA：分形拐点突破，突破K线放量才入场"

#include "Application.mqh"

/// @brief 响应 EA 初始化事件，委托应用层配置交易和指标资源。
/// @return 应用层初始化结果，失败时终止加载。
int OnInit()
{
   return(PvbInitialize());
}

/// @brief 响应 EA 卸载事件，委托应用层释放指标资源。
/// @param reason 终端传入的卸载原因代码。
void OnDeinit(const int reason)
{
   PvbShutdown(reason);
}

/// @brief 响应图表报价事件，委托应用层处理新柱与已收盘信号。
void OnTick()
{
   PvbProcessTick();
}
