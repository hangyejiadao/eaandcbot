//+------------------------------------------------------------------+
//|                                                     Signals.mqh  |
//|  黄金中长线因子 EA —— 信号层（IR_Mom 动量、双均线与波动率门控）   |
//+------------------------------------------------------------------+
#ifndef GTV_SIGNALS_MQH
#define GTV_SIGNALS_MQH

#include "MarketData.mqh"

/// @brief 计算指定回看周期的风险调整动量（Information Ratio Momentum, IR_Mom），使用已收盘 K 线（shift=1 起）。
/// @param period 回看收益率根数 N（例如 D1 60/120，H4 168）。
/// @param ir_out 输出计算得到的无量纲 IR_Mom 值：mean(r) / std(r) * sqrt(N)。
/// @return 历史收盘价完整且标准差大于零时返回 true，数据缺失或零波动返回 false。
bool GFV_CalcIRMomentum(const int period, double &ir_out)
{
   ir_out = 0.0;
   if(period < 5)
      return(false);

   double closes[];
   if(!GFV_CopyCloses(_Symbol, InpWorkTimeframe, 1, period + 1, closes))
      return(false);

   double sum = 0.0;
   double rets[];
   ArrayResize(rets, period);
   for(int i = 0; i < period; i++)
   {
      double prev = closes[i + 1];
      if(prev <= 0.0)
         return(false);
      double r = closes[i] / prev - 1.0;
      rets[i] = r;
      sum += r;
   }

   double mean = sum / (double)period;
   double sq_sum = 0.0;
   for(int i = 0; i < period; i++)
   {
      double diff = rets[i] - mean;
      sq_sum += diff * diff;
   }

   // 与 pandas rolling(n).std(ddof=1) 保持严格一致的无偏样本标准差
   double variance = sq_sum / (double)(period - 1);
   if(variance <= 1e-18)
      return(false);

   double std_dev = MathSqrt(variance);
   ir_out = (mean / std_dev) * MathSqrt((double)period);
   return(MathIsValidNumber(ir_out));
}

/// @brief 计算最近已收盘 K 线（shift=1）的 ATR/Close 在过去 window 根已收盘 K 线中的滚动百分位（0~100）。
/// @param window 滚动历史窗口根数（例如 500 根）。
/// @param rank_pct_out 输出百分位数值，单位为 %（0.0 ~ 100.0）。
/// @return 数据完整且计算成功时返回 true。
bool GFV_CalcAtrPctRank(const int window, double &rank_pct_out)
{
   rank_pct_out = 0.0;
   if(window < 20)
      return(false);

   double atr_arr[];
   double close_arr[];
   if(!GFV_CopyAtrSeries(1, window, atr_arr))
      return(false);
   if(!GFV_CopyCloses(_Symbol, InpWorkTimeframe, 1, window, close_arr))
      return(false);

   double curr_ratio = atr_arr[0] / close_arr[0];
   int lower_count = 0;
   int total_prev = window - 1;
   for(int i = 1; i < window; i++)
   {
      double hist_ratio = atr_arr[i] / close_arr[i];
      if(hist_ratio < curr_ratio)
         lower_count++;
   }

   rank_pct_out = ((double)lower_count / (double)total_prev) * 100.0;
   return(true);
}

/// @brief 评估波动率门控条件（基于 shift=1 最近已收盘 K 线），决定当前是否允许持仓。
/// @param atr_val 最近已收盘 K 线的 ATR 值，单位为价格。
/// @param close_ref 最近已收盘 K 线的收盘价，单位为价格。
/// @param atr_pct_out 输出当前 ATR/Close 百分比，单位为 %。
/// @return 通过所有已启用的波动率门控时返回 true，超限或数据无效时返回 false。
bool GFV_CheckVolGate(const double atr_val, const double close_ref, double &atr_pct_out)
{
   atr_pct_out = 0.0;
   if(atr_val <= 0.0 || close_ref <= 0.0)
      return(false);

   atr_pct_out = (atr_val / close_ref) * 100.0;
   if(InpUseVolFilter && atr_pct_out >= InpVolFilterMax)
      return(false);

   if(InpUseVolRankGate)
   {
      double rank_pct = 0.0;
      if(!GFV_CalcAtrPctRank(InpVolRankWindow, rank_pct))
         return(false);
      if(rank_pct >= InpVolRankMax)
         return(false);
   }
   return(true);
}

/// @brief 评估可选的美元指数（DXY）宏观过滤条件（基于 shift=1 已收盘 K 线）。
/// @param is_long true 表示检查多头过滤，false 表示检查空头过滤。
/// @return 未启用过滤或满足宏观顺风条件时返回 true，逆风或读取失败返回 false。
bool GFV_CheckDxyFilter(const bool is_long)
{
   if(!g_useDxy || g_dxyMa == INVALID_HANDLE)
      return(true);

   double dxy_closes[];
   if(!GFV_CopyCloses(InpDxySymbol, InpWorkTimeframe, 1, 1, dxy_closes))
      return(false);
   double dxy_ma = GFV_Value(g_dxyMa, 1);
   if(dxy_ma <= 0.0)
      return(false);

   if(is_long && dxy_closes[0] > dxy_ma)
      return(false);
   if(!is_long && dxy_closes[0] < dxy_ma)
      return(false);
   return(true);
}

/// @brief 综合评估最近已收盘 K 线（shift=1）的趋势/动量因子与波动率门控，输出目标持仓方向。
/// @param atr_out 输出最近已收盘 K 线的 ATR（价格单位）。
/// @param atr_pct_out 输出最近已收盘 K 线的 ATR/Close（% 单位）。
/// @param ir_out 输出最近已收盘 K 线的 IR_Mom 值（无量纲）。
/// @param desired_out 输出目标持仓方向：1=做多，-1=做空，0=空仓。
/// @return 所需指标与行情全部成功读取时返回 true；任一核心数据缺失时返回 false（调用方不调仓）。
bool GFV_EvaluateDesiredDirection(double &atr_out,
                                  double &atr_pct_out,
                                  double &ir_out,
                                  int &desired_out)
{
   atr_out     = 0.0;
   atr_pct_out = 0.0;
   ir_out      = 0.0;
   desired_out = 0;

   double closes[];
   if(!GFV_CopyCloses(_Symbol, InpWorkTimeframe, 1, 1, closes))
      return(false);
   double close_ref = closes[0];

   atr_out = GFV_Value(g_atr, 1);
   if(atr_out <= 0.0)
      return(false);

   // 1. 计算双均线信号（Mode 0 或 Mode 2 需要）
   int ma_dir = 0;
   if(InpSignalMode == 0 || InpSignalMode == 2)
   {
      double ma_fast = GFV_Value(g_maFast, 1);
      double ma_slow = GFV_Value(g_maSlow, 1);
      if(ma_fast <= 0.0 || ma_slow <= 0.0)
         return(false);
      if(ma_fast > ma_slow)
         ma_dir = 1;
      else if(ma_fast < ma_slow)
         ma_dir = -1;
   }

   // 2. 计算风险调整动量 IR_Mom 信号（Mode 1 或 Mode 2 需要）
   int ir_dir = 0;
   if(InpSignalMode == 1 || InpSignalMode == 2)
   {
      if(!GFV_CalcIRMomentum(InpIRPeriod, ir_out))
         return(false);
      if(ir_out > InpIRThreshold)
         ir_dir = 1;
      else if(ir_out < -InpIRThreshold)
         ir_dir = -1;
   }

   // 3. 合成方向信号
   int raw_dir = 0;
   if(InpSignalMode == 0)
      raw_dir = ma_dir;
   else if(InpSignalMode == 1)
      raw_dir = ir_dir;
   else
   {
      if(ma_dir == 1 && ir_dir == 1)
         raw_dir = 1;
      else if(ma_dir == -1 && ir_dir == -1)
         raw_dir = -1;
   }

   // 4. 波动率上限门控：高波动恐慌期强制空仓避险
   bool vol_ok = GFV_CheckVolGate(atr_out, close_ref, atr_pct_out);
   if(!vol_ok || raw_dir == 0)
   {
      desired_out = 0;
      return(true);
   }

   // 5. 结合交易方向限制（默认仅做多）与宏观过滤
   if(raw_dir == 1 && GFV_CheckDxyFilter(true))
      desired_out = 1;
   else if(raw_dir == -1 && InpTradeDirection == 1 && GFV_CheckDxyFilter(false))
      desired_out = -1;
   else
      desired_out = 0;

   return(true);
}

#endif
