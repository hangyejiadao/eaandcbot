// 应用层：编排生命周期、新柱、信号、冷却和交易状态。
#ifndef PVB_APPLICATION_MQH
#define PVB_APPLICATION_MQH

#include "MarketData.mqh"
#include "Signals.mqh"
#include "Execution.mqh"

/// @brief 初始化交易配置并创建工作周期的 ATR 句柄。
/// @return 句柄创建失败返回 INIT_FAILED，否则返回 INIT_SUCCEEDED。
int PvbInitialize()
{
   g_symbol = (InpTradeSymbol == "" ? _Symbol : InpTradeSymbol);
   trade.SetExpertMagicNumber(InpMagicNumber);
   trade.SetDeviationInPoints(InpSlippagePoints);

   g_atr_handle = iATR(g_symbol, InpWorkTimeframe, InpATRPeriod);
   if(g_atr_handle == INVALID_HANDLE)
   {
      Print("创建 ATR 指标句柄失败");
      return(INIT_FAILED);
   }
   PrintFormat("拐点突破放量 EA 启动：品种=%s 周期=%s 拐点强度=%d 放量=%.2f倍",
               g_symbol, EnumToString(InpWorkTimeframe), InpPivotStrength, InpVolumeMultiplier);
   return(INIT_SUCCEEDED);
}

/// @brief 响应卸载并释放 ATR 指标资源。
/// @param reason 终端传入的卸载原因代码。
void PvbShutdown(const int reason)
{
   if(g_atr_handle != INVALID_HANDLE)
   {
      IndicatorRelease(g_atr_handle);
      g_atr_handle = INVALID_HANDLE;
   }
}

/// @brief 在报价事件中按新 K 线编排数据、信号和交易，成功后记录拐点与冷却时间。
void PvbProcessTick()
{
   //--- 新 K 线检测
   MqlRates latest[];
   if(CopyRates(g_symbol, InpWorkTimeframe, 0, 1, latest) != 1)
      return;
   if(latest[0].time == g_last_bar_time)
      return;
   g_last_bar_time = latest[0].time;

   //--- 取历史 K 线（as_series：[0]为当前未收盘，[1]为刚收盘）
   MqlRates rates[];
   ArraySetAsSeries(rates, true);
   int copied = CopyRates(g_symbol, InpWorkTimeframe, 0, 300, rates);
   if(copied < 100)
      return;

   //--- 更新拐点：检查最新可确认的摆动点
   DetectSwing(rates, 1 + InpPivotStrength);

   //--- 一次一单：已有持仓直接返回
   if(HasOwnPosition())
      return;

   //--- 冷却：距上次入场不足 N 根 K 线不入场
   if(g_last_entry_time > 0)
   {
      int since = iBarShift(g_symbol, InpWorkTimeframe, g_last_entry_time);
      if(since >= 0 && since < InpCooldownBars)
         return;
   }

   //--- 多头：收盘新鲜上穿拐点高点 + 放量
   if(InpAllowBuy && g_swing_high > 0.0 && g_traded_high_time != g_swing_high_time)
   {
      if(PvbBuySignal(rates))
      {
         double atr;
         if(GetATR(1, atr) && OpenTrade(true, atr))
         {
            g_traded_high_time = g_swing_high_time;
            g_last_entry_time = rates[0].time;
            PrintFormat("多头突破入场：拐点高点=%.2f 收盘=%.2f 量比达标 ATR=%.2f",
                        g_swing_high, rates[1].close, atr);
            return;
         }
      }
   }

   //--- 空头：收盘新鲜下破拐点低点 + 放量
   if(InpAllowSell && g_swing_low > 0.0 && g_traded_low_time != g_swing_low_time)
   {
      if(PvbSellSignal(rates))
      {
         double atr;
         if(GetATR(1, atr) && OpenTrade(false, atr))
         {
            g_traded_low_time = g_swing_low_time;
            g_last_entry_time = rates[0].time;
            PrintFormat("空头突破入场：拐点低点=%.2f 收盘=%.2f 量比达标 ATR=%.2f",
                        g_swing_low, rates[1].close, atr);
            return;
         }
      }
   }
}

#endif
