//+------------------------------------------------------------------+
//|                                                 Application.mqh  |
//|  黄金中长线因子 EA —— 应用层（生命周期管理、句柄释放与新柱编排）  |
//+------------------------------------------------------------------+
#ifndef GTV_APPLICATION_MQH
#define GTV_APPLICATION_MQH

#include "Signals.mqh"
#include "Execution.mqh"

/// @brief 释放全部已创建的指标句柄并将其重置为 INVALID_HANDLE。
void GFV_ReleaseHandles()
{
   if(g_maFast != INVALID_HANDLE)
   {
      IndicatorRelease(g_maFast);
      g_maFast = INVALID_HANDLE;
   }
   if(g_maSlow != INVALID_HANDLE)
   {
      IndicatorRelease(g_maSlow);
      g_maSlow = INVALID_HANDLE;
   }
   if(g_atr != INVALID_HANDLE)
   {
      IndicatorRelease(g_atr);
      g_atr = INVALID_HANDLE;
   }
   if(g_dxyMa != INVALID_HANDLE)
   {
      IndicatorRelease(g_dxyMa);
      g_dxyMa = INVALID_HANDLE;
   }
   g_useDxy = false;
}

/// @brief 初始化交易配置、校验输入参数并创建工作周期的均线与 ATR 指标句柄。
/// @return 全部核心句柄创建成功返回 INIT_SUCCEEDED，任一步失败则释放已创建资源并返回 INIT_FAILED。
int GFV_Init()
{
   if(InpFastMA <= 0 || InpSlowMA <= 0 || InpATRPeriod <= 0 || InpIRPeriod < 5)
   {
      Print("[GoldTrendVF] 输入参数无效: 均线、ATR 或 IR 动量周期必须为正且 IR 周期 >= 5");
      return(INIT_FAILED);
   }

   trade.SetExpertMagicNumber(InpMagic);
   trade.SetDeviationInPoints(InpSlippagePoints);
   trade.SetTypeFillingBySymbol(_Symbol);

   g_maFast = iMA(_Symbol, InpWorkTimeframe, InpFastMA, 0, InpMAMethod, PRICE_CLOSE);
   g_maSlow = iMA(_Symbol, InpWorkTimeframe, InpSlowMA, 0, InpMAMethod, PRICE_CLOSE);
   g_atr    = iATR(_Symbol, InpWorkTimeframe, InpATRPeriod);

   if(g_maFast == INVALID_HANDLE || g_maSlow == INVALID_HANDLE || g_atr == INVALID_HANDLE)
   {
      PrintFormat("[GoldTrendVF] 核心指标句柄创建失败: symbol=%s tf=%s err=%d",
                  _Symbol, EnumToString(InpWorkTimeframe), GetLastError());
      GFV_ReleaseHandles();
      return(INIT_FAILED);
   }

   g_useDxy = false;
   if(InpUseDxyFilter)
   {
      g_dxyMa = iMA(InpDxySymbol, InpWorkTimeframe, InpDxyMAPeriod, 0, MODE_SMA, PRICE_CLOSE);
      if(g_dxyMa == INVALID_HANDLE)
      {
         PrintFormat("[GoldTrendVF] DXY 指标句柄创建失败 (%s), 自动关闭宏观过滤", InpDxySymbol);
         g_useDxy = false;
      }
      else
         g_useDxy = true;
   }

   PrintFormat("[GoldTrendVF] 初始化完成: symbol=%s workTF=%s mode=%d IRPeriod=%d VolMax=%.2f%% RankGate=%s",
               _Symbol, EnumToString(InpWorkTimeframe), InpSignalMode, InpIRPeriod,
               InpVolFilterMax, (InpUseVolRankGate ? "开启" : "关闭"));
   return(INIT_SUCCEEDED);
}

/// @brief 响应 EA 卸载事件，成对释放所有有效指标句柄。
/// @param reason 终端传入的卸载原因代码。
void GFV_Deinit(const int reason)
{
   GFV_ReleaseHandles();
   PrintFormat("[GoldTrendVF] 已卸载释放资源, reason=%d", reason);
}

/// @brief 检测工作周期（InpWorkTimeframe）是否产生了新的 K 线。
/// @return 检测到新 K 线开盘时更新 g_lastBar 并返回 true，否则返回 false。
bool IsNewDailyBar()
{
   datetime t = iTime(_Symbol, InpWorkTimeframe, 0);
   if(t == 0)
      return(false);
   if(t != g_lastBar)
   {
      g_lastBar = t;
      return(true);
   }
   return(false);
}

/// @brief 在每个报价事件中按工作周期新柱触发因子评估、风险门控平仓与顺势开仓。
void GFV_OnTick()
{
   if(!IsNewDailyBar())
      return;

   if(!AccountInfoInteger(ACCOUNT_TRADE_ALLOWED) ||
      (ENUM_SYMBOL_TRADE_MODE)SymbolInfoInteger(_Symbol, SYMBOL_TRADE_MODE) != SYMBOL_TRADE_MODE_FULL)
      return;

   double atr_val = 0.0;
   double atr_pct = 0.0;
   double ir_val  = 0.0;
   int desired    = 0;

   // 读取 shift=1 已收盘 K 线评估信号；数据未就绪时不误平仓、不交易
   if(!GFV_EvaluateDesiredDirection(atr_val, atr_pct, ir_val, desired))
      return;

   double long_vol  = GFV_PositionVolume(POSITION_TYPE_BUY);
   double short_vol = GFV_PositionVolume(POSITION_TYPE_SELL);

   // 先平掉与目标方向不符或触发波动率门控避险的现有持仓
   if(desired >= 0 && short_vol > 0.0)
   {
      if(InpVerbose)
         PrintFormat("[GoldTrendVF] 平空单: symbol=%s desired=%d ATR%%=%.2f%% IR=%.3f",
                     _Symbol, desired, atr_pct, ir_val);
      if(GFV_CloseAll())
         short_vol = 0.0;
   }
   if(desired <= 0 && long_vol > 0.0)
   {
      if(InpVerbose)
         PrintFormat("[GoldTrendVF] 平多单(动量转弱或高波门控触发): symbol=%s desired=%d ATR%%=%.2f%% IR=%.3f",
                     _Symbol, desired, atr_pct, ir_val);
      if(GFV_CloseAll())
         long_vol = 0.0;
   }

   if(desired == 0)
      return;

   // 防止同一方向重复加仓
   if(desired > 0 && long_vol <= 0.0)
      GFV_OpenPosition(1, atr_val, atr_pct, ir_val);
   else if(desired < 0 && short_vol <= 0.0)
      GFV_OpenPosition(-1, atr_val, atr_pct, ir_val);
}

#endif
