//+------------------------------------------------------------------+
//|                                                   MarketData.mqh |
//|  网格 EA 行情层：读取实时报价、H1 柱时间及已收盘指标，不含交易决策 |
//+------------------------------------------------------------------+
#ifndef GRIDEA_MARKETDATA_MQH
#define GRIDEA_MARKETDATA_MQH

#include "State.mqh"

/// @brief 读取当前图表品种的最新市场报价。
/// @param tick 输出最新报价结构体（包含 bid、ask 等报价货币字段）。
/// @return 报价读取成功时返回 true，无报价或终端读取失败时返回 false。
bool GridReadTick(MqlTick &tick)
{
   return SymbolInfoTick(_Symbol, tick);
}

/// @brief 获取当前图表品种 H1 周期当前未收盘 K 线（shift=0）的开盘时间。
/// @return H1 当前柱开盘时间戳（单位：服务器时间秒）；数据不可用时返回 0。
/// @note 仅用于检测新 H1 柱出现以触发间距刷新，不作为信号收盘确认值。
datetime GridGetH1BarTime()
{
   return iTime(_Symbol, PERIOD_H1, 0);
}

/// @brief 读取指定指标句柄在最近一根已收盘 K 线（shift=1）上的单个缓冲区数值。
/// @param handle 指标句柄，需为已成功创建的有效句柄。
/// @param buffer 指标缓冲区编号（如 ATR/MA 均为 0，ADX 主线为 0）。
/// @param value 输出指标值；读取失败或数值无效时置为 0.0，调用方不得当作有效数据使用。
/// @return 句柄有效、已计算柱数充足、返回数量为 1 且数值有效时返回 true，否则返回 false。
bool GridReadClosedIndicator(const int handle, const int buffer, double &value)
{
   value = 0.0;
   if(handle == INVALID_HANDLE)
      return false;
   if(BarsCalculated(handle) < 2)
      return false;

   double buf[];
   if(CopyBuffer(handle, buffer, 1, 1, buf) != 1)
      return false;
   if(!MathIsValidNumber(buf[0]) || buf[0] == EMPTY_VALUE)
      return false;

   value = buf[0];
   return true;
}

/// @brief 计算当前网格间距（价格单位）：ATR 模式下取 H1 已收盘 ATR×系数，并受最小点数保底。
/// @return 计算后的网格间距（单位：报价价格差）。
/// @note 使用当前品种 PERIOD_H1 最近已收盘 K 线（shift=1）的 ATR 主缓冲区（编号 0）；若 ATR 不可用则回退为固定点数间距。
double GridComputeStepPrice()
{
   double step = InpFixedStepPoints * _Point;
   if(InpUseAtrStep)
   {
      double atr = 0.0;
      if(GridReadClosedIndicator(g_hAtr, 0, atr) && atr > 0.0)
         step = atr * InpAtrCoef;
   }
   double minStep = InpMinStepPoints * _Point;
   if(step < minStep)
      step = minStep;
   return step;
}

/// @brief 读取趋势过滤所需的 H1 最近已收盘 K 线（shift=1）指标快照。
/// @param ma 输出 H1 趋势均线值（SMA 缓冲区 0，单位：报价价格）。
/// @param adx 输出 H1 ADX 主线值（ADX 缓冲区 0=MAIN_LINE，无量纲）；若读取失败则保持 0.0。
/// @param atr 输出 H1 ATR 值（ATR 缓冲区 0，单位：报价价格差）。
/// @return 均线和 ATR 均成功读取且大于 0 时返回 true；任一关键指标未就绪时返回 false。
/// @note 与原策略保持一致：仅要求 MA 与 ATR 大于 0 才认为趋势指标可用，ADX 读取失败时按 0.0 处理。
bool GridReadTrendIndicators(double &ma, double &adx, double &atr)
{
   ma  = 0.0;
   adx = 0.0;
   atr = 0.0;

   bool maOk  = GridReadClosedIndicator(g_hMa, 0, ma);
   GridReadClosedIndicator(g_hAdx, 0, adx);
   bool atrOk = GridReadClosedIndicator(g_hAtr, 0, atr);

   if(!maOk || !atrOk || ma <= 0.0 || atr <= 0.0)
      return false;
   return true;
}

#endif
