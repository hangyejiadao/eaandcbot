//+------------------------------------------------------------------+
//|                                                  MarketData.mqh  |
//|  黄金中长线因子 EA —— 行情与指标读取层（严格校验长度与数值有效性） |
//+------------------------------------------------------------------+
#ifndef GTV_MARKETDATA_MQH
#define GTV_MARKETDATA_MQH

#include "State.mqh"

/// @brief 读取指定指标句柄在给定已收盘 K 线偏移处的单个数值（缓冲区编号 0）。
/// @param handle 指标句柄，必须不为 INVALID_HANDLE。
/// @param shift K 线偏移量，1 表示最近一根已收盘 K 线，避免当前柱重绘与未来函数。
/// @return 读取成功且数值有效正数时返回对应指标值，失败或数据不足返回 0.0。
double GFV_Value(const int handle, const int shift)
{
   if(handle == INVALID_HANDLE || shift < 0)
      return(0.0);
   if(BarsCalculated(handle) <= shift)
      return(0.0);

   double buf[1];
   ResetLastError();
   int copied = CopyBuffer(handle, 0, shift, 1, buf);
   if(copied != 1)
      return(0.0);
   if(!MathIsValidNumber(buf[0]) || buf[0] == EMPTY_VALUE)
      return(0.0);
   return(buf[0]);
}

/// @brief 读取指定品种和周期在已收盘 K 线窗口内的收盘价序列（按时间序列索引：0 为 shift 起点）。
/// @param symbol 品种名称。
/// @param timeframe K 线周期。
/// @param start_shift 起始 K 线偏移（通常传 1 代表最近已收盘 K 线）。
/// @param count 需要读取的 K 线根数。
/// @param closes 输出一维动态数组，已设置为 AsSeries（索引 0 对应 start_shift，索引越大越旧）。
/// @return 实际拷贝数量等于请求数量且全部数值合法时返回 true。
bool GFV_CopyCloses(const string symbol,
                    const ENUM_TIMEFRAMES timeframe,
                    const int start_shift,
                    const int count,
                    double &closes[])
{
   if(count <= 0 || start_shift < 0)
      return(false);
   ArrayResize(closes, count);
   ArraySetAsSeries(closes, true);
   ResetLastError();
   int copied = CopyClose(symbol, timeframe, start_shift, count, closes);
   if(copied != count)
      return(false);
   for(int i = 0; i < count; i++)
   {
      if(!MathIsValidNumber(closes[i]) || closes[i] <= 0.0)
         return(false);
   }
   return(true);
}

/// @brief 读取工作周期 ATR 指标在已收盘窗口内的序列（缓冲区编号 0，AsSeries 顺序）。
/// @param start_shift 起始 K 线偏移（1 表示最近已收盘柱）。
/// @param count 请求根数。
/// @param atr_series 输出动态数组，索引 0 对应 start_shift。
/// @return 数量完整且全部数值有效正数时返回 true。
bool GFV_CopyAtrSeries(const int start_shift, const int count, double &atr_series[])
{
   if(g_atr == INVALID_HANDLE || count <= 0 || start_shift < 0)
      return(false);
   if(BarsCalculated(g_atr) < start_shift + count)
      return(false);
   ArrayResize(atr_series, count);
   ArraySetAsSeries(atr_series, true);
   ResetLastError();
   int copied = CopyBuffer(g_atr, 0, start_shift, count, atr_series);
   if(copied != count)
      return(false);
   for(int i = 0; i < count; i++)
   {
      if(!MathIsValidNumber(atr_series[i]) || atr_series[i] <= 0.0 || atr_series[i] == EMPTY_VALUE)
         return(false);
   }
   return(true);
}

/// @brief 获取当前交易品种的实时点差。
/// @return 当前点差，单位为 point。
long GFV_SpreadPoints()
{
   return((long)SymbolInfoInteger(_Symbol, SYMBOL_SPREAD));
}

#endif
