// 行情层：读取指标数据，不执行交易。
#ifndef PVB_MARKETDATA_MQH
#define PVB_MARKETDATA_MQH

#include "State.mqh"

/// @brief 读取交易品种工作周期的 ATR 主缓冲区（编号 0）。
/// @param shift K 线偏移，调用方使用 1 读取最近已收盘 K 线。
/// @param atr 输出 ATR 价格距离，读取失败时不可使用。
/// @return 读取一项且 ATR 大于零时返回 true。
bool GetATR(const int shift, double &atr)
{
   double buffer[];
   if(CopyBuffer(g_atr_handle, 0, shift, 1, buffer) != 1)
      return(false);
   atr = buffer[0];
   return(atr > 0.0);
}

#endif
