#ifndef QP_GOLD_BREAKOUT_STATUS_PANEL_MQH
#define QP_GOLD_BREAKOUT_STATUS_PANEL_MQH

#include "../Core/Utils.mqh"
#include "../Risk/DailyRisk.mqh"
#include "../Risk/TradeGuards.mqh"
#include "../Trade/PositionRepository.mqh"

//+------------------------------------------------------------------+
//|                         图表状态面板                             |
//+------------------------------------------------------------------+
/// @brief 刷新图表左上角的运行状态、单日收益、开仓次数、点差和持仓信息。
/// @note 关闭 InpShowStatusPanel 时会清空图表 Comment，不绘制额外对象。
void UpdateStatusPanel()
{
   if(!InpShowStatusPanel)
   {
      Comment("");
      return;
   }

   double daily_return = GetDailyReturnPercent();
   double spread       = GetCurrentSpreadPrice();
   int today_trades    = GetTodayEntryCount();

   string state = g_daily_limit_triggered ?
      "单日风控已触发" :
      "正常运行";

   Comment(
      "黄金趋势突破EA（MT5）\n",
      "品种：", g_symbol,
      "  固定手数：", DoubleToString(NormalizeVolume(InpFixedLot), 2), "\n",
      "状态：", state, "\n",
      "今日收益率：", DoubleToString(daily_return, 2), "%\n",
      "今日开仓：", today_trades, "/", InpMaxTradesPerDay, "\n",
      "当前点差：", DoubleToString(spread, 2), "\n",
      "持仓状态：", HasStrategyPosition() ? "持仓中" : "等待突破"
   );
}
//+------------------------------------------------------------------+
#endif
