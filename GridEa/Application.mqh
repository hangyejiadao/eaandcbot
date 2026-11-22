//+------------------------------------------------------------------+
//|                                                  Application.mqh |
//|  网格 EA 应用层：封装生命周期、资源协调、主流程编排与状态面板类   |
//+------------------------------------------------------------------+
#ifndef GRIDEA_APPLICATION_MQH
#define GRIDEA_APPLICATION_MQH

#include "MarketData.mqh"
#include "Signals.mqh"
#include "Execution.mqh"
#include "Panel.mqh"

/// @brief 网格 EA 应用控制器类，组合配置、状态、行情、信号、执行与面板组件并负责 EA 全生命周期编排。
class CGridApplication
{
private:
   /// @brief 策略参数配置组件。
   CGridConfig     m_config;

   /// @brief 运行时状态与持久化组件。
   CGridState      m_state;

   /// @brief 行情报价与 H1 指标管理组件。
   CGridMarketData m_market;

   /// @brief 信号与风控条件判定组件。
   CGridSignals    m_signals;

   /// @brief 持仓查询与交易请求执行组件。
   CGridExecution  m_execution;

   /// @brief 图表左上角大号状态面板组件。
   CGridPanel      m_panel;

   /// @brief 刷新当前生效的网格间距并写入运行状态。
   void RefreshStep()
   {
      m_state.SetStepPrice(m_market.ComputeStepPrice(m_config));
   }

   /// @brief 在图表左上角更新网格 EA 实时运行状态面板。
   /// @param buy 当前多头持仓篮子统计快照。
   /// @param sell 当前空头持仓篮子统计快照。
   void UpdateComment(const SideStats &buy, const SideStats &sell)
   {
      m_panel.Update(m_config, m_state, buy, sell);
   }

   /// @brief 在多空双侧同时持仓时优先尝试盈利侧冲抵亏损侧的对冲削仓平仓。
   /// @param buy 当前多头持仓篮子统计快照。
   /// @param sell 当前空头持仓篮子统计快照。
   /// @return 触发对冲平仓且至少成功平掉 1 笔持仓时返回 true，未触发或全部失败时返回 false。
   /// @note 副作用：基于稳定 ticket 快照批量平仓（先平被冲抵亏损单，再平盈利篮子），并逐笔记录成交结果与部分成功日志。
   bool TryHedgeClose(const SideStats &buy, const SideStats &sell)
   {
      if(!m_config.UseHedgeClose())
         return false;
      if(buy.count == 0 || sell.count == 0)
         return false;

      double minNet = m_config.HedgeNetProfit();
      if(buy.profit <= minNet && sell.profit <= minNet)
         return false;

      PositionSnapshot buyItems[];
      PositionSnapshot sellItems[];
      m_execution.CollectSidePositions(POSITION_TYPE_BUY, buyItems);
      m_execution.CollectSidePositions(POSITION_TYPE_SELL, sellItems);

      HedgePlan plan;
      ulong     closeTickets[];
      if(!m_signals.BuildHedgeClosePlan(buyItems, sellItems, plan, closeTickets))
         return false;

      int total = ArraySize(closeTickets);
      PrintFormat("GridEa对冲削仓：盈利侧=%s(%d笔 浮盈=%.2f) 冲抵亏损侧=%s(%d笔 浮亏=%.2f) 预计净盈亏=%.2f",
                  plan.winType == POSITION_TYPE_BUY ? "多头" : "空头", plan.winCount, plan.winProfit,
                  plan.lossType == POSITION_TYPE_BUY ? "多头" : "空头", plan.lossCount, plan.lossProfit,
                  plan.netProfit);

      int closed = m_execution.CloseTickets(closeTickets, "对冲平仓");
      if(closed < total)
         PrintFormat("GridEa对冲削仓部分完成：成功=%d/%d symbol=%s magic=%I64d",
                     closed, total, m_config.Symbol(), m_config.Magic());
      return (closed > 0);
   }

   /// @brief 管理单侧持仓篮子的止盈与止损平仓，并在整篮止损成功后写入该侧冷却时间。
   /// @param type 持仓篮子方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @param s 该方向的持仓统计快照。
   /// @param tick 当前品种最新报价。
   /// @note 副作用：可能触发整篮平仓，并在整篮止损全部平完后更新对应方向冷却截止时间并持久化。
   void ManageBasket(const ENUM_POSITION_TYPE type, const SideStats &s, const MqlTick &tick)
   {
      if(s.count == 0)
         return;

      //--- 优先检查篮子止盈
      if(m_signals.IsBasketTakeProfit(type, s, tick))
      {
         PrintFormat("GridEa篮子止盈：%s %d笔 浮盈=%.2f 均价=%.5f",
                     type == POSITION_TYPE_BUY ? "多头" : "空头", s.count, s.profit, s.avgPrice);
         m_execution.CloseSide(type);
         return;
      }

      //--- 其次检查单篮浮亏止损
      if(m_signals.IsBasketStopLoss(s))
      {
         PrintFormat("GridEa篮子止损：%s %d笔 浮亏=%.2f，整篮平仓并冷却%d小时",
                     type == POSITION_TYPE_BUY ? "多头" : "空头", s.count, s.profit, m_config.StopCooldownHours());
         if(m_execution.CloseSide(type))
         {
            datetime until = TimeCurrent() + m_config.StopCooldownHours() * 3600;
            m_state.SetCooldownUntil(type, until);
            m_state.Save();
         }
      }
   }

   /// @brief 尝试按 H1 已收盘 K 线均线信号（实体突破反转，或平仓后仍存在逆势单时的均线顺势接力）开立首层仓位。
   /// @param buy 当前多头持仓篮子统计快照。
   /// @param sell 当前空头持仓篮子统计快照。
   /// @return 成功开立一笔首层仓位时返回 true，未触发或被拦截时返回 false。
   /// @note 每根 H1 已收盘 K 线最多尝试开仓一次（仅在满足开仓条件真正发起下单时记入去重时间戳，避免同柱重复开单或失败死循环）；
   ///       仅当目标方向持仓为 0 层且通过方向模式、冷却期、趋势过滤与总手数上限校验时开仓，并入同向网格篮子管理。
   bool TryOpenMaBreakoutLayer(const SideStats &buy, const SideStats &sell)
   {
      int      signal                = 0;
      bool     isCounterContinuation = false;
      datetime closedBarTime         = 0;
      double   openPrice             = 0.0;
      double   closePrice            = 0.0;
      double   maValue               = 0.0;
      if(!m_signals.EvaluateMaEntry(buy, sell, signal, isCounterContinuation,
                                    closedBarTime, openPrice, closePrice, maValue))
         return false;
      if(signal == 0 || closedBarTime <= 0 || closedBarTime == m_state.LastMaBreakoutBarTime())
         return false;

      ENUM_POSITION_TYPE type = (signal > 0) ? POSITION_TYPE_BUY : POSITION_TYPE_SELL;
      SideStats targetStats   = (type == POSITION_TYPE_BUY) ? buy : sell;
      if(targetStats.count > 0)
         return false;
      if(!m_signals.CanAttemptOpenLayer(type, targetStats, TimeCurrent()))
         return false;

      double totalLots = buy.lots + sell.lots;
      double volume    = m_execution.LotForLayer(0, totalLots);
      if(volume <= 0.0)
         return false;

      m_state.SetLastMaBreakoutBarTime(closedBarTime);
      if(m_execution.OpenLayer(type, volume))
      {
         PrintFormat("GridEa%s：%s H1柱=%s 开=%.5f 收=%.5f MA=%.5f 手数=%.2f",
                     isCounterContinuation ? "残余逆势单均线顺势开首层" : "均线实体突破反转开首层",
                     type == POSITION_TYPE_BUY ? "多头" : "空头",
                     TimeToString(closedBarTime, TIME_DATE | TIME_MINUTES),
                     openPrice, closePrice, maValue, volume);
         return true;
      }
      return false;
   }

   /// @brief 尝试为指定方向开立新的一层网格仓位（每 tick 每侧最多尝试开一层）。
   /// @param type 目标开仓方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @param s 该方向的当前持仓统计快照。
   /// @param totalLots 当前双侧合计持仓手数（单位：手）。
   /// @param tick 当前品种最新报价。
   void TryOpenLayer(const ENUM_POSITION_TYPE type, const SideStats &s,
                     const double totalLots, const MqlTick &tick)
   {
      if(!m_signals.CanAttemptOpenLayer(type, s, TimeCurrent()))
         return;

      double volume = m_execution.LotForLayer(s.count, totalLots);
      if(volume <= 0.0)
         return;

      if(m_signals.IsLayerPriceTriggered(type, s, tick))
         m_execution.OpenLayer(type, volume);
   }

public:
   /// @brief 构造网格 EA 应用控制器实例。
   CGridApplication()
   {
   }

   /// @brief 初始化网格 EA：加载并校验配置、装配组件依赖、创建 H1 指标句柄、恢复持久化状态并刷新初始间距。
   /// @return 全部步骤成功返回 INIT_SUCCEEDED；参数非法返回 INIT_PARAMETERS_INCORRECT；句柄创建失败时释放已建句柄并返回 INIT_FAILED。
   int Initialize()
   {
      m_config.LoadFromInputs(_Symbol);
      int valid = m_config.Validate();
      if(valid != INIT_SUCCEEDED)
         return valid;

      m_state.Configure(m_config);
      m_execution.Configure(m_config, m_state);
      m_signals.Bind(m_config, m_state, m_market);
      m_panel.Configure(m_config);

      if(!m_market.InitializeHandles(m_config))
      {
         m_panel.Clear();
         return INIT_FAILED;
      }

      m_state.Load();
      SideStats initBuy  = m_execution.CollectSideStats(POSITION_TYPE_BUY);
      SideStats initSell = m_execution.CollectSideStats(POSITION_TYPE_SELL);
      m_state.SetHadPositions(initBuy.count > 0 || initSell.count > 0);
      RefreshStep();
      PrintFormat("GridEa启动：锚点=%.5f 间距=%.5f 峰值权益=%.2f 停机=%s",
                  m_state.Anchor(), m_state.StepPrice(), m_state.PeakEquity(),
                  m_state.IsHalted() ? "是" : "否");
      return INIT_SUCCEEDED;
   }

   /// @brief 响应 EA 卸载事件：释放所有有效指标句柄并清空图表状态面板。
   /// @param reason 终端传入的卸载原因代码。
   void Shutdown(const int reason)
   {
      m_market.ReleaseHandles();
      m_panel.Clear();
   }

   /// @brief 响应报价事件，按“权益硬止损 → H1 新柱刷新间距 → 篮子平仓 → 空仓重置锚点 → 开新层 → 面板更新”顺序编排主循环。
   void ProcessTick()
   {
      MqlTick tick;
      if(!m_market.ReadTick(tick))
         return;

      SideStats buy  = m_execution.CollectSideStats(POSITION_TYPE_BUY);
      SideStats sell = m_execution.CollectSideStats(POSITION_TYPE_SELL);

      if(m_state.IsHalted())
      {
         UpdateComment(buy, sell);
         return;
      }

      //--- 更新历史权益峰值并检查权益回撤硬止损
      double equity     = AccountInfoDouble(ACCOUNT_EQUITY);
      double peakEquity = m_state.PeakEquity();
      if(equity > peakEquity)
      {
         peakEquity = equity;
         m_state.SetPeakEquity(peakEquity);
         m_state.Save();
      }
      if(m_signals.IsEquityStopTriggered(equity, peakEquity))
      {
         PrintFormat("GridEa权益硬止损触发：峰值=%.2f 当前=%.2f 回撤=%.2f%%，全平停机",
                     peakEquity, equity, (peakEquity - equity) / peakEquity * 100.0);
         m_execution.CloseSide(POSITION_TYPE_BUY);
         m_execution.CloseSide(POSITION_TYPE_SELL);
         m_state.SetHalted(true);
         m_state.Save();
         return;
      }

      //--- 检测到新 H1 K 线时刷新动态间距
      datetime barTime = m_market.GetH1BarTime();
      if(barTime > 0 && barTime != m_state.LastBarTime())
      {
         m_state.SetLastBarTime(barTime);
         RefreshStep();
      }

      //--- 记录平仓前是否持有仓位；若双侧有仓则优先尝试盈利冲抵亏损的对冲削仓解套
      if(buy.count > 0 || sell.count > 0)
         m_state.SetHadPositions(true);
      if(TryHedgeClose(buy, sell))
      {
         buy  = m_execution.CollectSideStats(POSITION_TYPE_BUY);
         sell = m_execution.CollectSideStats(POSITION_TYPE_SELL);
      }

      //--- 剩余持仓继续按单侧篮子止盈与止损规则管理
      ManageBasket(POSITION_TYPE_BUY, buy, tick);
      ManageBasket(POSITION_TYPE_SELL, sell, tick);

      //--- 平仓后重新统计持仓；仅在初始无有效锚点或从有仓转为双侧空仓时重置锚点（空仓等待期间锚点保持固定）
      buy  = m_execution.CollectSideStats(POSITION_TYPE_BUY);
      sell = m_execution.CollectSideStats(POSITION_TYPE_SELL);
      if(buy.count == 0 && sell.count == 0)
      {
         if(m_state.Anchor() <= 0.0 || m_state.HadPositions())
         {
            double newAnchor = (tick.bid + tick.ask) * 0.5;
            if(newAnchor > 0.0)
            {
               m_state.SetAnchor(newAnchor);
               m_state.SetHadPositions(false);
               m_state.Save();
            }
         }
      }

      //--- 开新层（时段过滤仅拦截新开仓，不拦截平仓）
      if(!m_signals.IsSessionBlocked(TimeCurrent()))
      {
         //--- 先检测 H1 已收盘 K 线实体突破均线反转首层入场（目标侧空仓时顺势开 1 笔并入该侧篮子）
         if(TryOpenMaBreakoutLayer(buy, sell))
         {
            buy  = m_execution.CollectSideStats(POSITION_TYPE_BUY);
            sell = m_execution.CollectSideStats(POSITION_TYPE_SELL);
         }

         double totalLots = buy.lots + sell.lots;
         TryOpenLayer(POSITION_TYPE_BUY, buy, totalLots, tick);
         //--- 多头若刚开新层则总手数已变化，空头侧用最新合计再判断
         buy = m_execution.CollectSideStats(POSITION_TYPE_BUY);
         TryOpenLayer(POSITION_TYPE_SELL, sell, buy.lots + sell.lots, tick);
         sell = m_execution.CollectSideStats(POSITION_TYPE_SELL);
      }

      m_state.SetHadPositions(buy.count > 0 || sell.count > 0);
      UpdateComment(buy, sell);
   }
};

#endif
