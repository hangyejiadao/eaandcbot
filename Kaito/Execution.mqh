//+------------------------------------------------------------------+
//|                                                    Execution.mqh |
//|      Kaito EA 执行层：手数计算、风控检查、仓位查询与市价下单平仓 |
//+------------------------------------------------------------------+
#ifndef KAITO_EXECUTION_MQH
#define KAITO_EXECUTION_MQH

#property strict

#include <Trade\Trade.mqh>
#include "Inputs.mqh"
#include "State.mqh"
#include "MarketData.mqh"

/// @brief 交易执行与风控管理器，负责 CTrade 配置、手数规范化、仓位识别、开平仓及日内回撤保护。
class CKaitoTradeExecutor
{
private:
   /// @brief MQL5 标准交易请求执行器，仅由本类调用。
   CTrade m_trade;
   /// @brief 目标交易品种名称。
   string m_symbol;

   /// @brief 对开平仓动作施加 0~30 秒的随机执行延迟（受交易时段剩余时间约束，用于自营机构防同质化）。
   /// @param market 行情层对象，用于查询当前交易时段剩余秒数。
   /// @note 消费 1 次 MathRand() 调用；仅在实盘与测试器需要随机执行延迟时调用，且不超过交易时段结束前 20 秒。
   void ApplyExecutionDelay(const CKaitoMarketData &market) const
   {
      int seconds = MathRand() % 31;
      if(seconds == 0)
         return;
      int remaining = market.GetSessionRemainingSeconds(m_symbol);
      if(remaining > 0)
         seconds = MathMin(seconds, MathMax(0, remaining - 20));
      if(seconds > 0)
         Sleep(1000 * seconds);
   }

   /// @brief 识别当前已选中持仓所属的 Kaito 腿编号。
   /// @param state 运行状态对象，读取各腿注释 legComment。
   /// @return 属于本 EA 且匹配注释时返回腿编号 0~2；否则返回 -1。
   int GetSelectedPositionLeg(const SKaitoRuntimeState &state) const
   {
      if(PositionGetInteger(POSITION_MAGIC) != InpMagicNumber ||
         PositionGetString(POSITION_SYMBOL) != m_symbol)
         return(-1);
      string comment = PositionGetString(POSITION_COMMENT);
      for(int i = 0; i < KAITO_LEG_COUNT; i++)
      {
         if(comment == state.legComment[i])
            return(i);
      }
      return(-1);
   }

   /// @brief 判断当前已选中持仓是否满足本次平仓条件。
   /// @param market 行情层对象，用于将持仓开仓服务器时间换算至策略基准时钟。
   /// @param state 运行状态对象。
   /// @param closeAll true 表示无条件平掉所有本策略持仓；false 表示仅平掉开仓时间早于当日策略零点的遗留仓位。
   /// @param strategyMidnight 当日策略基准零点时间戳（单位：秒）。
   /// @return 需要平仓时返回 true，否则返回 false。
   bool NeedsCloseSelectedPosition(const CKaitoMarketData &market,
                                   const SKaitoRuntimeState &state,
                                   const bool closeAll,
                                   const datetime strategyMidnight) const
   {
      if(GetSelectedPositionLeg(state) < 0)
         return(false);
      if(closeAll)
         return(true);
      datetime posStrategyTime = market.ToStrategyTime((datetime)PositionGetInteger(POSITION_TIME), state);
      return(posStrategyTime < strategyMidnight);
   }

public:
   /// @brief 构造函数。
   CKaitoTradeExecutor() : m_symbol("")
   {
   }

   /// @brief 初始化交易执行器，配置魔术码、保证金模式并按品种自动匹配成交填充模式。
   /// @param symbol 目标交易品种名称。
   /// @param fillingOk 输出是否成功按品种匹配成交填充模式（FOK/IOC）。
   void Configure(const string symbol, bool &fillingOk)
   {
      m_symbol = symbol;
      m_trade.SetExpertMagicNumber(InpMagicNumber);
      m_trade.SetMarginMode();
      fillingOk = m_trade.SetTypeFillingBySymbol(m_symbol);
   }

   /// @brief 检查并执行自营机构单日最大净值回撤保护。
   /// @param market 行情层对象，用于平仓前校验品种是否处于可交易时段。
   /// @param state 运行状态对象，函数将更新 drawdownDay、dayBalance 与 lossHit。
   /// @param justBreached 输出标志：本次调用刚触发日回撤熔断时为 true，供应用层立即刷新面板。
   /// @note 当日触发熔断后，将先构建持仓 ticket 快照再逐笔平仓，未平掉的仓位将在下一次 tick/timer 重试。
   void CheckDailyLoss(const CKaitoMarketData &market,
                       SKaitoRuntimeState &state,
                       bool &justBreached)
   {
      justBreached = false;
      if(!InpUseDailyDD)
         return;

      datetime strategyNow = market.ToStrategyTime(TimeCurrent(), state);
      datetime today       = (datetime)((long)strategyNow / 86400 * 86400);
      if(state.drawdownDay != today)
      {
         state.drawdownDay = today;
         state.dayBalance  = AccountInfoDouble(ACCOUNT_BALANCE);
         state.lossHit     = false;
         Print("DAILY DD: new day. Start balance ", DoubleToString(state.dayBalance, 2), " | limit -",
               DoubleToString(InpMaxDailyLossPct, 2), "% = ",
               DoubleToString(state.dayBalance * (1.0 - InpMaxDailyLossPct / 100.0), 2));
      }
      if(state.dayBalance <= 0.0)
         return;

      double equity = AccountInfoDouble(ACCOUNT_EQUITY);
      double limit  = state.dayBalance * (1.0 - InpMaxDailyLossPct / 100.0);
      if(!state.lossHit && equity <= limit)
      {
         state.lossHit = true;
         justBreached  = true;
         Print("DAILY DD BREACHED: equity ", equity, " <= limit ", limit,
               " (start ", state.dayBalance, "). Closing ALL positions, no new trades today.");
      }

      if(!state.lossHit)
         return;

      //--- 先生成待平仓 ticket 快照，避免在持仓集合变化时依赖索引遍历
      ulong tickets[];
      int count = 0;
      for(int i = PositionsTotal() - 1; i >= 0; i--)
      {
         ulong ticket = PositionGetTicket(i);
         if(ticket > 0 && market.GetSessionRemainingSeconds(PositionGetString(POSITION_SYMBOL)) > 0)
         {
            ArrayResize(tickets, count + 1);
            tickets[count] = ticket;
            count++;
         }
      }
      for(int i = 0; i < count; i++)
      {
         ResetLastError();
         if(!m_trade.PositionClose(tickets[i]))
         {
            Print("DAILY DD: failed to close #", tickets[i],
                  " retcode ", m_trade.ResultRetcode(), " - will retry next tick");
         }
      }
   }

   /// @brief 根据风险模式、资金基数、止损价格距离及 ±5% 随机扰动计算目标交易手数。
   /// @param state 运行状态对象，读取初始余额 initialBalance。
   /// @param side 订单方向（ORDER_TYPE_BUY 或 ORDER_TYPE_SELL）。
   /// @param price 预期开仓价格（单位：报价价格）。
   /// @param distance 止损价格距离（单位：报价价格）。
   /// @return 按品种最小/最大手数与步长规范化后的手数（单位：手）；品种步长无效时返回 0。
   /// @note 消费 1 次 MathRand() 调用，严格保持与原版手数公式及舍入行为一致。
   double CalculateLots(const SKaitoRuntimeState &state,
                        const ENUM_ORDER_TYPE side,
                        const double price,
                        const double distance) const
   {
      double tick    = SymbolInfoDouble(m_symbol, SYMBOL_TRADE_TICK_SIZE);
      double value   = SymbolInfoDouble(m_symbol, SYMBOL_TRADE_TICK_VALUE_LOSS);
      double step    = SymbolInfoDouble(m_symbol, SYMBOL_VOLUME_STEP);
      double minimum = SymbolInfoDouble(m_symbol, SYMBOL_VOLUME_MIN);
      double maximum = SymbolInfoDouble(m_symbol, SYMBOL_VOLUME_MAX);
      double volume  = 0.0;

      if(tick <= 0.0 || value <= 0.0 || step <= 0.0)
      {
         Print(side == ORDER_TYPE_BUY ? "calclotsBuy" : "calclotsSell", ": invalid symbol specs");
      }
      else
      {
         double base = (InpBaseMoneyMode == CustomBalance ? (double)InpCustomBalance :
                       (InpBaseMoneyMode == CurrentEquity ? AccountInfoDouble(ACCOUNT_EQUITY) : state.initialBalance));
         double lotLoss = distance / tick * value;
         double profit  = 0.0;
         double stop    = price + (side == ORDER_TYPE_BUY ? -distance : distance);
         if(price > 0.0 && distance > 0.0 && OrderCalcProfit(side, m_symbol, 1.0, price, stop, profit) && profit < 0.0)
            lotLoss = -profit;
         volume = minimum;
         if(lotLoss > 0.0)
            volume = MathMax(minimum, MathMin(maximum, MathMax(minimum, MathFloor((base * KaitoGetRiskPercent() / 100.0 / lotLoss) / step) * step)));
      }

      int jitter = MathRand() % 11 - 5;
      if(step <= 0.0)
         return(0.0);

      volume = MathRound(volume * (1.0 + jitter / 100.0) / step) * step;
      volume = MathMax(minimum, MathMin(maximum, (int)(volume / step) * step));

      if(InpRiskType == FixedLots)
      {
         volume = MathMax(minimum, MathRound(InpLots / step) * step);
         if(maximum > 0.0)
            volume = MathMin(volume, maximum);
         volume = NormalizeDouble(volume, 8);
      }
      return(volume);
   }

   /// @brief 在经纪商单品种持仓/挂单总量上限内裁剪请求买入手数。
   /// @param desired 期望开仓手数（单位：手）。
   /// @return 满足品种 SYMBOL_VOLUME_LIMIT 限制后的可用手数（单位：手）；不足最小手数时返回 0。
   double AvailableBuyVolume(const double desired) const
   {
      double limit = SymbolInfoDouble(m_symbol, SYMBOL_VOLUME_LIMIT);
      if(limit <= 0.0)
         return(desired);

      double used = 0.0;
      for(int i = 0; i < PositionsTotal(); i++)
      {
         if(PositionGetTicket(i) > 0 &&
            PositionGetString(POSITION_SYMBOL) == m_symbol &&
            PositionGetInteger(POSITION_TYPE) == POSITION_TYPE_BUY)
            used += PositionGetDouble(POSITION_VOLUME);
      }
      for(int i = 0; i < OrdersTotal(); i++)
      {
         if(OrderGetTicket(i) > 0 && OrderGetString(ORDER_SYMBOL) == m_symbol)
         {
            ENUM_ORDER_TYPE kind = (ENUM_ORDER_TYPE)OrderGetInteger(ORDER_TYPE);
            if(kind == ORDER_TYPE_BUY_LIMIT || kind == ORDER_TYPE_BUY_STOP || kind == ORDER_TYPE_BUY_STOP_LIMIT)
               used += OrderGetDouble(ORDER_VOLUME_CURRENT);
         }
      }

      double step = SymbolInfoDouble(m_symbol, SYMBOL_VOLUME_STEP);
      double left = limit - used;
      if(step > 0.0)
         left = MathFloor(left / step + 1e-7) * step;
      if(left < SymbolInfoDouble(m_symbol, SYMBOL_VOLUME_MIN))
         return(0.0);
      return(MathMin(desired, NormalizeDouble(left, 8)));
   }

   /// @brief 扫描当前全部持仓，标记本策略各腿是否已有在持仓位。
   /// @param state 运行状态对象，用于比对魔术码、品种与各腿注释。
   /// @param occupied 输出布尔数组（长度 3），occupied[i]=true 表示腿 i 已有持仓。
   void GetOccupiedLegs(const SKaitoRuntimeState &state, bool &occupied[]) const
   {
      ArrayResize(occupied, KAITO_LEG_COUNT);
      ArrayInitialize(occupied, false);
      for(int i = 0; i < PositionsTotal(); i++)
      {
         if(PositionGetTicket(i) > 0)
         {
            int leg = GetSelectedPositionLeg(state);
            if(leg >= 0)
               occupied[leg] = true;
         }
      }
   }

   /// @brief 平掉满足条件的到期持仓（日终全平或隔日遗留仓位清理）。
   /// @param market 行情层对象，用于交易时段校验、时区换算与随机延迟上限约束。
   /// @param state 运行状态对象。
   /// @param closeAll true 表示平掉所有本策略持仓；false 表示仅平掉早于当日策略零点的遗留单。
   /// @param strategyMidnight 当日策略基准零点时间戳（单位：秒）。
   /// @note 先确认存在目标仓位且处于交易时段内，再执行随机延迟并基于 ticket 快照逐笔平仓。
   void CloseDuePositions(const CKaitoMarketData &market,
                          const SKaitoRuntimeState &state,
                          const bool closeAll,
                          const datetime strategyMidnight)
   {
      bool found = false;
      for(int i = PositionsTotal() - 1; i >= 0; i--)
      {
         if(PositionGetTicket(i) > 0 && NeedsCloseSelectedPosition(market, state, closeAll, strategyMidnight))
         {
            found = true;
            break;
         }
      }
      if(!found || market.GetSessionRemainingSeconds(m_symbol) == 0)
         return;

      ApplyExecutionDelay(market);

      //--- 延迟后重新采集稳定的待平仓 ticket 快照，避免遍历过程中持仓集合变动
      ulong tickets[];
      int count = 0;
      for(int i = PositionsTotal() - 1; i >= 0; i--)
      {
         ulong ticket = PositionGetTicket(i);
         if(ticket > 0 && NeedsCloseSelectedPosition(market, state, closeAll, strategyMidnight))
         {
            ArrayResize(tickets, count + 1);
            tickets[count] = ticket;
            count++;
         }
      }

      for(int i = 0; i < count; i++)
      {
         ResetLastError();
         if(m_trade.PositionClose(tickets[i]))
         {
            Print(closeAll ? "Closing Position..." : "Closing a position left open from an earlier day...");
         }
         else
         {
            int err = GetLastError();
            PrintFormat("Kaito: 平仓失败 | ticket=#%I64u | symbol=%s | retcode=%u %s | err=%d",
                        tickets[i], m_symbol, m_trade.ResultRetcode(), m_trade.ResultRetcodeDescription(), err);
         }
      }
   }

   /// @brief 为指定腿执行市价买入并附带硬止损（无止盈）。
   /// @param market 行情层对象，用于检查可交易时段与执行延迟。
   /// @param state 运行状态对象，读取对应腿的订单注释。
   /// @param leg 腿编号（0~2）。
   /// @param requestedVolume 请求开仓手数（单位：手）。
   /// @param stopDistance 止损价格距离（单位：报价价格）。
   /// @return 市价买单发送并执行成功时返回 true；权限、时段、额度、保证金不足或下单失败返回 false。
   bool OpenLeg(const CKaitoMarketData &market,
                const SKaitoRuntimeState &state,
                const int leg,
                const double requestedVolume,
                const double stopDistance)
   {
      if(leg < 0 || leg >= KAITO_LEG_COUNT)
         return(false);

      long mode = SymbolInfoInteger(m_symbol, SYMBOL_TRADE_MODE);
      if((mode != SYMBOL_TRADE_MODE_FULL && mode != SYMBOL_TRADE_MODE_LONGONLY) ||
         market.GetSessionRemainingSeconds(m_symbol) == 0)
         return(false);

      ApplyExecutionDelay(market);

      double ask = NormalizeDouble(SymbolInfoDouble(m_symbol, SYMBOL_ASK), _Digits);
      double sl  = NormalizeDouble(ask - stopDistance, _Digits);
      double margin = 0.0;
      if(ask <= 0.0 || stopDistance <= 0.0 || requestedVolume <= 0.0)
         return(false);

      double volume = AvailableBuyVolume(requestedVolume);
      if(volume <= 0.0)
      {
         Print("Kaito: ", state.legComment[leg], " skipped - the broker's volume limit for ", m_symbol, " is already reached.");
         return(false);
      }
      if(volume < requestedVolume)
      {
         Print("Kaito: ", state.legComment[leg], " reduced from ", DoubleToString(requestedVolume, 2),
               " to ", DoubleToString(volume, 2), " lots to stay inside the broker's volume limit for ", m_symbol);
      }

      if(OrderCalcMargin(ORDER_TYPE_BUY, m_symbol, volume, ask, margin) &&
         margin > AccountInfoDouble(ACCOUNT_MARGIN_FREE))
      {
         Print("Kaito: ", state.legComment[leg], " skipped - insufficient free margin.");
         return(false);
      }

      ResetLastError();
      if(m_trade.Buy(volume, m_symbol, ask, sl, 0.0, state.legComment[leg]))
         return(true);

      int buyError = GetLastError();
      Print("Kaito: ", state.legComment[leg], " BUY FAILED retcode=", m_trade.ResultRetcode(),
            " ", m_trade.ResultRetcodeDescription(), " GetLastError=", buyError);
      return(false);
   }
};

#endif // KAITO_EXECUTION_MQH
//+------------------------------------------------------------------+
