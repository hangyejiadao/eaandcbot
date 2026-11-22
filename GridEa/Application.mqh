//+------------------------------------------------------------------+
//|                                                  Application.mqh |
//|  网格 EA 应用层：生命周期、资源管理、主流程编排与图表状态面板     |
//+------------------------------------------------------------------+
#ifndef GRIDEA_APPLICATION_MQH
#define GRIDEA_APPLICATION_MQH

#include "MarketData.mqh"
#include "Signals.mqh"
#include "Execution.mqh"

/// @brief 校验外部输入参数合法性，阻止不安全或无意义配置加载。
/// @return 全部参数合法时返回 INIT_SUCCEEDED，存在非法参数时返回 INIT_PARAMETERS_INCORRECT。
int GridValidateInputs()
{
   if(InpMaxLayers < 1 || InpLotPerLayer <= 0.0 || InpMaxTotalLots <= 0.0)
   {
      Print("GridEa参数错误：层数/手数必须为正");
      return INIT_PARAMETERS_INCORRECT;
   }
   if(InpLotMultiplier < 1.0 || InpLotMultiplier > 1.3)
   {
      PrintFormat("GridEa参数错误：手数倍数只允许1.0~1.3，当前%.2f", InpLotMultiplier);
      return INIT_PARAMETERS_INCORRECT;
   }
   if(InpEquityStopPercent <= 0.0 || InpEquityStopPercent >= 100.0)
   {
      Print("GridEa参数错误：权益回撤硬止损%应在(0,100)之间");
      return INIT_PARAMETERS_INCORRECT;
   }
   return INIT_SUCCEEDED;
}

/// @brief 释放全部已创建的 H1 指标句柄，并将其重置为 INVALID_HANDLE。
void GridReleaseHandles()
{
   if(g_hAtr != INVALID_HANDLE)
   {
      IndicatorRelease(g_hAtr);
      g_hAtr = INVALID_HANDLE;
   }
   if(g_hAdx != INVALID_HANDLE)
   {
      IndicatorRelease(g_hAdx);
      g_hAdx = INVALID_HANDLE;
   }
   if(g_hMa != INVALID_HANDLE)
   {
      IndicatorRelease(g_hMa);
      g_hMa = INVALID_HANDLE;
   }
}

/// @brief 刷新当前生效的网格间距并写入运行状态 g_stepPrice。
void GridRefreshStep()
{
   g_stepPrice = GridComputeStepPrice();
}

/// @brief 在图表左上角更新网格 EA 实时运行状态面板。
/// @param buy 当前多头持仓篮子统计快照。
/// @param sell 当前空头持仓篮子统计快照。
void GridUpdateComment(const SideStats &buy, const SideStats &sell)
{
   double equity     = AccountInfoDouble(ACCOUNT_EQUITY);
   double stepPoints = (_Point > 0.0) ? (g_stepPrice / _Point) : 0.0;
   double drawdown   = (g_peakEquity > 0.0) ? ((g_peakEquity - equity) / g_peakEquity * 100.0) : 0.0;

   string text = StringFormat(
      "GridEa v1.00  %s\n锚点: %.5f  间距: %.5f (%.0f点)\n多头: %d层 %.2f手 均价 %.5f 浮盈 %.2f\n空头: %d层 %.2f手 均价 %.5f 浮盈 %.2f\n权益: %.2f  峰值: %.2f  回撤: %.2f%%\n状态: %s",
      _Symbol, g_anchor, g_stepPrice, stepPoints,
      buy.count, buy.lots, buy.avgPrice, buy.profit,
      sell.count, sell.lots, sell.avgPrice, sell.profit,
      equity, g_peakEquity, drawdown,
      g_halted ? "已停机（需人工处理）" : "运行中");
   Comment(text);
}

/// @brief 管理单侧持仓篮子的止盈与止损平仓，并在整篮止损成功后写入该侧冷却时间。
/// @param type 持仓篮子方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
/// @param s 该方向的持仓统计快照。
/// @param tick 当前品种最新报价。
/// @note 副作用：可能触发整篮平仓，并在整篮止损全部平完后更新 g_buyCooldownUntil/g_sellCooldownUntil 并持久化。
void GridManageBasket(const ENUM_POSITION_TYPE type, const SideStats &s, const MqlTick &tick)
{
   if(s.count == 0)
      return;

   //--- 优先检查篮子止盈
   if(GridIsBasketTakeProfit(type, s, tick))
   {
      PrintFormat("GridEa篮子止盈：%s %d笔 浮盈=%.2f 均价=%.5f",
                  type == POSITION_TYPE_BUY ? "多头" : "空头", s.count, s.profit, s.avgPrice);
      GridCloseSide(type);
      return;
   }

   //--- 其次检查单篮浮亏止损
   if(GridIsBasketStopLoss(s))
   {
      PrintFormat("GridEa篮子止损：%s %d笔 浮亏=%.2f，整篮平仓并冷却%d小时",
                  type == POSITION_TYPE_BUY ? "多头" : "空头", s.count, s.profit, InpStopCooldownHours);
      if(GridCloseSide(type))
      {
         datetime until = TimeCurrent() + InpStopCooldownHours * 3600;
         if(type == POSITION_TYPE_BUY)
            g_buyCooldownUntil = until;
         else
            g_sellCooldownUntil = until;
         GridSaveState();
      }
   }
}

/// @brief 尝试为指定方向开立新的一层网格仓位（每 tick 每侧最多尝试开一层）。
/// @param type 目标开仓方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
/// @param s 该方向的当前持仓统计快照。
/// @param totalLots 当前双侧合计持仓手数（单位：手）。
/// @param tick 当前品种最新报价。
void GridTryOpenLayer(const ENUM_POSITION_TYPE type, const SideStats &s,
                      const double totalLots, const MqlTick &tick)
{
   if(!GridCanAttemptOpenLayer(type, s, TimeCurrent()))
      return;

   double volume = GridLotForLayer(s.count, totalLots);
   if(volume <= 0.0)
      return;

   if(GridIsLayerPriceTriggered(type, s, tick))
      GridOpenLayer(type, volume);
}

/// @brief 初始化网格 EA：校验参数、配置交易对象、创建 H1 指标句柄、恢复持久化状态并刷新初始间距。
/// @return 全部步骤成功返回 INIT_SUCCEEDED；参数非法返回 INIT_PARAMETERS_INCORRECT；句柄创建失败时释放已建句柄并返回 INIT_FAILED。
int GridInitialize()
{
   int valid = GridValidateInputs();
   if(valid != INIT_SUCCEEDED)
      return valid;

   g_trade.SetExpertMagicNumber(InpMagic);
   g_trade.SetDeviationInPoints(GRID_TRADE_DEVIATION_POINTS);

   ResetLastError();
   g_hAtr = iATR(_Symbol, PERIOD_H1, InpAtrPeriod);
   g_hAdx = iADX(_Symbol, PERIOD_H1, GRID_ADX_PERIOD);
   g_hMa  = iMA(_Symbol, PERIOD_H1, InpMaPeriod, 0, MODE_SMA, PRICE_CLOSE);
   if(g_hAtr == INVALID_HANDLE || g_hAdx == INVALID_HANDLE || g_hMa == INVALID_HANDLE)
   {
      int err = GetLastError();
      PrintFormat("GridEa指标句柄创建失败：symbol=%s err=%d", _Symbol, err);
      GridReleaseHandles();
      return INIT_FAILED;
   }

   GridLoadState();
   GridRefreshStep();
   PrintFormat("GridEa启动：锚点=%.5f 间距=%.5f 峰值权益=%.2f 停机=%s",
               g_anchor, g_stepPrice, g_peakEquity, g_halted ? "是" : "否");
   return INIT_SUCCEEDED;
}

/// @brief 响应 EA 卸载事件：释放所有有效指标句柄并清空图表状态文本。
/// @param reason 终端传入的卸载原因代码。
void GridShutdown(const int reason)
{
   GridReleaseHandles();
   Comment("");
}

/// @brief 响应报价事件，按“权益硬止损 → H1 新柱刷新间距 → 篮子平仓 → 空仓重置锚点 → 开新层 → 面板更新”顺序编排主循环。
void GridProcessTick()
{
   MqlTick tick;
   if(!GridReadTick(tick))
      return;

   SideStats buy  = GridCollectSideStats(POSITION_TYPE_BUY);
   SideStats sell = GridCollectSideStats(POSITION_TYPE_SELL);

   if(g_halted)
   {
      GridUpdateComment(buy, sell);
      return;
   }

   //--- 更新历史权益峰值并检查权益回撤硬止损
   double equity = AccountInfoDouble(ACCOUNT_EQUITY);
   if(equity > g_peakEquity)
   {
      g_peakEquity = equity;
      GridSaveState();
   }
   if(GridIsEquityStopTriggered(equity, g_peakEquity))
   {
      PrintFormat("GridEa权益硬止损触发：峰值=%.2f 当前=%.2f 回撤=%.2f%%，全平停机",
                  g_peakEquity, equity, (g_peakEquity - equity) / g_peakEquity * 100.0);
      GridCloseSide(POSITION_TYPE_BUY);
      GridCloseSide(POSITION_TYPE_SELL);
      g_halted = true;
      GridSaveState();
      return;
   }

   //--- 检测到新 H1 K 线时刷新动态间距
   datetime barTime = GridGetH1BarTime();
   if(barTime > 0 && barTime != g_lastBarTime)
   {
      g_lastBarTime = barTime;
      GridRefreshStep();
   }

   //--- 先管理已有篮子的止盈与止损平仓
   GridManageBasket(POSITION_TYPE_BUY, buy, tick);
   GridManageBasket(POSITION_TYPE_SELL, sell, tick);

   //--- 平仓后重新统计持仓，并在双侧空仓时按现价中间价重置锚点
   buy  = GridCollectSideStats(POSITION_TYPE_BUY);
   sell = GridCollectSideStats(POSITION_TYPE_SELL);
   if(buy.count == 0 && sell.count == 0)
   {
      double newAnchor = (tick.bid + tick.ask) * 0.5;
      if(MathAbs(newAnchor - g_anchor) > _Point)
      {
         g_anchor = newAnchor;
         GridSaveState();
      }
   }

   //--- 开新层（时段过滤仅拦截新开仓，不拦截平仓）
   if(!GridIsSessionBlocked(TimeCurrent()))
   {
      double totalLots = buy.lots + sell.lots;
      GridTryOpenLayer(POSITION_TYPE_BUY, buy, totalLots, tick);
      //--- 多头若刚开新层则总手数已变化，空头侧用最新合计再判断
      SideStats buyAfter = GridCollectSideStats(POSITION_TYPE_BUY);
      GridTryOpenLayer(POSITION_TYPE_SELL, sell, buyAfter.lots + sell.lots, tick);
   }

   GridUpdateComment(buy, sell);
}

#endif
