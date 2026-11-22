//+------------------------------------------------------------------+
//|                                                    Execution.mqh |
//|  网格 EA 执行层：持仓统计、手数规范化、下单平仓及交易结果登记     |
//+------------------------------------------------------------------+
#ifndef GRIDEA_EXECUTION_MQH
#define GRIDEA_EXECUTION_MQH

#include "State.mqh"

/// @brief 统计当前图表品种、本 EA 魔术号下某一方向（多头或空头）的全部持仓篮子信息。
/// @param type 持仓方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
/// @return 汇总后的单侧持仓统计结构体；无持仓时各字段为 0。
SideStats GridCollectSideStats(const ENUM_POSITION_TYPE type)
{
   SideStats s;
   s.count    = 0;
   s.lots     = 0.0;
   s.avgPrice = 0.0;
   s.profit   = 0.0;
   s.minOpen  = 0.0;
   s.maxOpen  = 0.0;

   double weighted = 0.0;
   for(int i = PositionsTotal() - 1; i >= 0; i--)
   {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != _Symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC) != InpMagic)
         continue;
      if((ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE) != type)
         continue;

      double vol  = PositionGetDouble(POSITION_VOLUME);
      double open = PositionGetDouble(POSITION_PRICE_OPEN);
      s.count++;
      s.lots   += vol;
      weighted += open * vol;
      s.profit += PositionGetDouble(POSITION_PROFIT) + PositionGetDouble(POSITION_SWAP);
      if(s.minOpen == 0.0 || open < s.minOpen)
         s.minOpen = open;
      if(open > s.maxOpen)
         s.maxOpen = open;
   }
   if(s.lots > 0.0)
      s.avgPrice = weighted / s.lots;
   return s;
}

/// @brief 按当前品种最小、最大手数和手数步长规范化下单手数。
/// @param vol 原始计划手数（单位：手）。
/// @return 向下对齐步长并钳制在品种允许区间内的手数（单位：手，保留两位小数）。
double GridNormalizeVolume(double vol)
{
   double minVol  = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MIN);
   double maxVol  = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MAX);
   double stepVol = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_STEP);
   if(stepVol > 0.0)
      vol = MathFloor(vol / stepVol) * stepVol;
   vol = MathMax(minVol, MathMin(maxVol, vol));
   return NormalizeDouble(vol, 2);
}

/// @brief 计算指定层序的下单手数，并校验是否超出双侧总手数上限。
/// @param layerIndex 当前层序号（从 0 起算，单位：层）。
/// @param currentTotalLots 当前双侧已有总持仓手数（单位：手）。
/// @return 合规下单手数（单位：手）；若加上新层后超过总手数上限则返回 0.0。
double GridLotForLayer(const int layerIndex, const double currentTotalLots)
{
   double vol = InpLotPerLayer * MathPow(InpLotMultiplier, (double)layerIndex);
   vol = GridNormalizeVolume(vol);
   if(currentTotalLots + vol > InpMaxTotalLots + 1e-9)
      return 0.0;   // 总手数上限已满，不再开新层
   return vol;
}

/// @brief 登记单次交易请求结果：成功时清零连续失败计数，连续失败达上限时触发停机并持久化。
/// @param ok 本次交易请求是否被视为成功。
/// @param action 交易动作描述（用于日志排查，如“开多”“开空”“平仓”）。
/// @return 交易成功返回 true，失败返回 false。
/// @note 副作用：更新 g_failCount；当连续失败次数达到 GRID_MAX_CONSECUTIVE_FAILURES 时置 g_halted=true 并保存状态。
bool GridRegisterTradeResult(const bool ok, const string action)
{
   if(ok)
   {
      g_failCount = 0;
      return true;
   }

   g_failCount++;
   PrintFormat("GridEa交易失败：%s symbol=%s magic=%I64d retcode=%u %s（连续失败%d次）",
               action, _Symbol, InpMagic, g_trade.ResultRetcode(), g_trade.ResultRetcodeDescription(), g_failCount);
   if(g_failCount >= GRID_MAX_CONSECUTIVE_FAILURES)
   {
      g_halted = true;
      GridSaveState();
      Print("GridEa连续3次交易失败，已停机，请人工检查后重启");
   }
   return false;
}

/// @brief 按市价开立一层指定方向仓位，并校验返回码与登记交易结果。
/// @param type 开仓方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
/// @param volume 已规范化的下单手数（单位：手）。
/// @return 交易提交且返回码为 DONE、DONE_PARTIAL 或 PLACED 时返回 true，否则返回 false。
bool GridOpenLayer(const ENUM_POSITION_TYPE type, const double volume)
{
   ResetLastError();
   bool ok = false;
   if(type == POSITION_TYPE_BUY)
      ok = g_trade.Buy(volume, _Symbol, 0.0, 0.0, 0.0, InpOrderComment);
   else
      ok = g_trade.Sell(volume, _Symbol, 0.0, 0.0, 0.0, InpOrderComment);

   uint ret = g_trade.ResultRetcode();
   bool success = ok && (ret == TRADE_RETCODE_DONE || ret == TRADE_RETCODE_DONE_PARTIAL || ret == TRADE_RETCODE_PLACED);
   return GridRegisterTradeResult(success, type == POSITION_TYPE_BUY ? "开多" : "开空");
}

/// @brief 平掉当前品种、本 EA 魔术号下某一方向的全部持仓。
/// @param type 待平仓方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
/// @return 全部目标持仓均平仓成功时返回 true；若存在任一笔平仓失败则返回 false。
/// @note 先收集稳定 ticket 快照再逐笔执行平仓，避免成交引起持仓集合变化导致索引错位；逐笔记录结果并支持部分成功语义。
bool GridCloseSide(const ENUM_POSITION_TYPE type)
{
   ulong tickets[];
   int count = 0;
   for(int i = PositionsTotal() - 1; i >= 0; i--)
   {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != _Symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC) != InpMagic)
         continue;
      if((ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE) != type)
         continue;

      ArrayResize(tickets, count + 1);
      tickets[count] = ticket;
      count++;
   }

   bool allOk = true;
   for(int k = 0; k < count; k++)
   {
      ResetLastError();
      bool ok = g_trade.PositionClose(tickets[k]);
      uint ret = g_trade.ResultRetcode();
      bool success = ok && (ret == TRADE_RETCODE_DONE || ret == TRADE_RETCODE_DONE_PARTIAL);
      if(!GridRegisterTradeResult(success, "平仓"))
         allOk = false;
   }
   return allOk;
}

#endif
