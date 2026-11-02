#ifndef QP_GOLD_BREAKOUT_LIFECYCLE_MQH
#define QP_GOLD_BREAKOUT_LIFECYCLE_MQH

#include "../Core/Utils.mqh"
#include "../Risk/DailyRisk.mqh"
#include "../Risk/TradeGuards.mqh"
#include "../Strategy/Indicators.mqh"
#include "../Execution/EntryExecutor.mqh"
#include "../Strategy/BreakoutStrategy.mqh"
#include "../Trade/PositionManager.mqh"
#include "../UI/StatusPanel.mqh"

//+------------------------------------------------------------------+
//|                         生命周期实现                             |
//+------------------------------------------------------------------+
/// @brief 释放当前 EA 持有的全部指标句柄，并将句柄复位为无效状态。
/// @note 可在初始化失败和正常卸载时重复调用，不会重复释放无效句柄。
void ReleaseIndicatorHandles()
{
   if(g_atr_handle != INVALID_HANDLE)
   {
      IndicatorRelease(g_atr_handle);
      g_atr_handle = INVALID_HANDLE;
   }

   if(g_trend_ema_handle != INVALID_HANDLE)
   {
      IndicatorRelease(g_trend_ema_handle);
      g_trend_ema_handle = INVALID_HANDLE;
   }
}

/// @brief 初始化交易品种、输入参数、指标句柄、交易对象和当日风控状态。
/// @return 初始化成功返回 INIT_SUCCEEDED；参数或资源创建失败时返回对应 INIT_* 错误码。
/// @note 任一步失败都会释放已创建的指标句柄，避免初始化失败时泄漏资源。
int InitializeExpert()
{
   g_symbol = InpTradeSymbol;

   if(StringLen(g_symbol) == 0)
      g_symbol = _Symbol;

   if(!SymbolSelect(g_symbol, true))
   {
      Print("无法选择交易品种：", g_symbol);
      return(INIT_FAILED);
   }

   if(InpFixedLot <= 0.0 ||
      InpBreakoutLookback < 3 ||
      InpATRPeriod <= 0 ||
      InpTrendEMAPeriod <= 0)
   {
      Print("参数错误，请检查手数、突破周期、ATR和EMA周期。");
      return(INIT_PARAMETERS_INCORRECT);
   }

   if(InpMinStopPrice <= 0.0 ||
      InpMaxStopPrice < InpMinStopPrice ||
      InpMinTakeProfitPrice <= 0.0 ||
      InpMaxTakeProfitPrice < InpMinTakeProfitPrice)
   {
      Print("止损止盈参数范围错误。");
      return(INIT_PARAMETERS_INCORRECT);
   }

   g_atr_handle = iATR(
      g_symbol,
      InpEntryTimeframe,
      InpATRPeriod
   );

   if(g_atr_handle == INVALID_HANDLE)
   {
      Print("ATR句柄创建失败。");
      ReleaseIndicatorHandles();
      return(INIT_FAILED);
   }

   g_trend_ema_handle = iMA(
      g_symbol,
      InpTrendTimeframe,
      InpTrendEMAPeriod,
      0,
      MODE_EMA,
      PRICE_CLOSE
   );

   if(g_trend_ema_handle == INVALID_HANDLE)
   {
      Print("EMA句柄创建失败。");
      ReleaseIndicatorHandles();
      return(INIT_FAILED);
   }

   trade.SetExpertMagicNumber(InpMagicNumber);
   trade.SetDeviationInPoints(InpSlippagePoints);
   trade.SetTypeFillingBySymbol(g_symbol);
   trade.SetAsyncMode(false);

   RefreshDailyState();

   g_last_entry_bar_time =
      iTime(g_symbol, InpEntryTimeframe, 0);

   Print(
      "黄金趋势突破EA初始化成功，品种=", g_symbol,
      "，入场周期=", EnumToString(InpEntryTimeframe),
      "，趋势周期=", EnumToString(InpTrendTimeframe)
   );

   return(INIT_SUCCEEDED);
}

/// @brief 执行 EA 卸载清理，释放全部指标句柄并清空图表状态面板。
/// @param reason 终端传入的卸载原因，用于保持生命周期接口完整。
void DeinitializeExpert(const int reason)
{
   ReleaseIndicatorHandles();
   Comment("");
}

/// @brief 执行每个报价事件的完整处理流程。
/// @note 单日状态和持仓保护在每个 tick 执行；突破信号只在入场周期出现新 K 线时检测，
///       使用索引 0 的 K 线开盘时间进行去重，不会在同一根 K 线重复触发。
void ProcessTick()
{
   RefreshDailyState();
   DailyRiskAllowsTrading();
   ManageOpenPositions();
   UpdateStatusPanel();

   datetime current_bar_time =
      iTime(g_symbol, InpEntryTimeframe, 0);

   if(current_bar_time <= 0)
      return;

   if(current_bar_time == g_last_entry_bar_time)
      return;

   g_last_entry_bar_time = current_bar_time;

   CheckBreakoutSignal();
}
//+------------------------------------------------------------------+
#endif
