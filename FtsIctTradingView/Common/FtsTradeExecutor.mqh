//+------------------------------------------------------------------+
//|                                             FtsTradeExecutor.mqh |
//|     FTS ICT 系列 EA 通用交易执行、仓位风控与保本/移动止损器      |
//+------------------------------------------------------------------+
#ifndef FTS_ICT_COMMON_TRADE_EXECUTOR_MQH
#define FTS_ICT_COMMON_TRADE_EXECUTOR_MQH

#property strict

#include <Trade/Trade.mqh>

/// @brief 下单手数计算模式。
enum ENUM_FTS_LOT_MODE
{
   FTS_LOT_FIXED        = 0, // 固定手数
   FTS_LOT_RISK_PERCENT = 1  // 按账户余额百分比风险与止损距离计算手数
};

/// @brief 交易执行配置结构体。
struct FtsTradeConfig
{
   string            symbol;
   ulong             magic;
   ENUM_FTS_LOT_MODE lotMode;
   double            fixedLot;
   double            riskPercent;
   double            maxLot;
   int               slippagePoints;
   double            maxSpreadPoints;     // <= 0 不限制点差
   int               maxOpenPositions;    // 同一时间最大持仓笔数
   int               maxTradesPerDay;     // 每日最大开仓笔数（<= 0 不限）
   bool              closeOppositeSignal; // 反向信号到来时先平掉对向持仓
   bool              useBreakeven;        // 是否启用 R 倍保本
   double            breakevenTriggerRR;  // 浮盈达到几倍 R 时将止损移至开仓价
   double            breakevenOffsetPts;  // 保本额外锁定点数（>= 0）
   bool              useTrailingStop;     // 是否启用盈利移动止损
   double            trailingStartPts;    // 启动移动止损所需盈利点数
   double            trailingDistPts;     // 移动止损回撤距离点数
   double            trailingStepPts;     // 最小调整步长点数
   bool              verboseLog;

   void Reset()
   {
      symbol              = "";
      magic               = 0;
      lotMode             = FTS_LOT_FIXED;
      fixedLot            = 0.01;
      riskPercent         = 1.0;
      maxLot              = 10.0;
      slippagePoints      = 30;
      maxSpreadPoints     = 0.0;
      maxOpenPositions    = 1;
      maxTradesPerDay     = 0;
      closeOppositeSignal = true;
      useBreakeven        = false;
      breakevenTriggerRR  = 1.0;
      breakevenOffsetPts  = 5.0;
      useTrailingStop     = false;
      trailingStartPts    = 0.0;
      trailingDistPts     = 0.0;
      trailingStepPts     = 10.0;
      verboseLog          = true;
   }
};

/// @brief 通用风控与下单执行管理器：统一处理点差/止损距离合规、按风险算手数、平仓与保本移动止损。
class CFtsTradeExecutor
{
private:
   FtsTradeConfig m_cfg;
   CTrade         m_trade;
   int            m_lastDayKey;
   int            m_tradesToday;

   static int MakeDayKey(const datetime t)
   {
      MqlDateTime st;
      TimeToStruct(t, st);
      return(st.year * 10000 + st.mon * 100 + st.day);
   }

   void RefreshDayCounter(const datetime nowTime)
   {
      int key = MakeDayKey(nowTime);
      if(key != m_lastDayKey)
      {
         m_lastDayKey  = key;
         m_tradesToday = 0;
      }
   }

   void ResolveFilling()
   {
      long fillMask = SymbolInfoInteger(m_cfg.symbol, SYMBOL_FILLING_MODE);
      if((fillMask & SYMBOL_FILLING_IOC) != 0)
         m_trade.SetTypeFilling(ORDER_FILLING_IOC);
      else if((fillMask & SYMBOL_FILLING_FOK) != 0)
         m_trade.SetTypeFilling(ORDER_FILLING_FOK);
      else
         m_trade.SetTypeFilling(ORDER_FILLING_RETURN);
   }

public:
   CFtsTradeExecutor()
   {
      m_cfg.Reset();
      m_lastDayKey  = 0;
      m_tradesToday = 0;
   }

   /// @brief 注入配置并校验基础参数，初始化 CTrade 参数。
   bool Configure(const FtsTradeConfig &cfg, string &errorReason)
   {
      errorReason = "";
      if(cfg.symbol == "")
      {
         errorReason = "交易品种不能为空";
         return(false);
      }
      if(!SymbolSelect(cfg.symbol, true))
      {
         errorReason = "无法订阅交易品种: " + cfg.symbol;
         return(false);
      }
      if(cfg.fixedLot <= 0.0)
      {
         errorReason = "固定手数必须大于 0";
         return(false);
      }
      if(cfg.lotMode == FTS_LOT_RISK_PERCENT && (cfg.riskPercent <= 0.0 || cfg.riskPercent > 20.0))
      {
         errorReason = "风险百分比必须在 (0, 20] 之间";
         return(false);
      }
      if(cfg.maxOpenPositions <= 0)
      {
         errorReason = "最大持仓笔数必须大于 0";
         return(false);
      }

      m_cfg = cfg;
      m_lastDayKey  = 0;
      m_tradesToday = 0;

      m_trade.SetExpertMagicNumber(m_cfg.magic);
      m_trade.SetDeviationInPoints((ulong)MathMax(m_cfg.slippagePoints, 0));
      m_trade.SetAsyncMode(false);
      m_trade.LogLevel(LOG_LEVEL_ERRORS);
      ResolveFilling();
      return(true);
   }

   /// @brief 按品种精度规范化价格。
   double NormalizePrice(const double price) const
   {
      if(!MathIsValidNumber(price) || price <= 0.0)
         return(0.0);
      int digits = (int)SymbolInfoInteger(m_cfg.symbol, SYMBOL_DIGITS);
      return(NormalizeDouble(price, digits));
   }

   /// @brief 按品种最小/最大手数与步长规范化下单手数。
   double NormalizeLot(const double rawLot) const
   {
      if(!MathIsValidNumber(rawLot) || rawLot <= 0.0)
         return(0.0);

      double minLot  = SymbolInfoDouble(m_cfg.symbol, SYMBOL_VOLUME_MIN);
      double maxLot  = SymbolInfoDouble(m_cfg.symbol, SYMBOL_VOLUME_MAX);
      double stepLot = SymbolInfoDouble(m_cfg.symbol, SYMBOL_VOLUME_STEP);
      if(minLot <= 0.0)  minLot  = 0.01;
      if(maxLot <= 0.0)  maxLot  = 100.0;
      if(stepLot <= 0.0) stepLot = 0.01;

      double capMax = (m_cfg.maxLot > 0.0) ? MathMin(maxLot, m_cfg.maxLot) : maxLot;
      if(capMax < minLot)
         capMax = minLot;

      double clamped = MathMin(MathMax(rawLot, minLot), capMax);
      double steps   = MathFloor((clamped - minLot + 1e-12) / stepLot);
      double lots    = minLot + steps * stepLot;
      if(lots < minLot)
         lots = minLot;
      if(lots > capMax)
         lots = capMax;

      return(NormalizeDouble(lots, 2));
   }

   /// @brief 根据开仓价与止损价（及资金风险模式）计算本次开仓手数。
   double ComputeOrderLot(const bool isBuy, const double entryPrice, const double slPrice) const
   {
      if(m_cfg.lotMode == FTS_LOT_FIXED || slPrice <= 0.0)
         return(NormalizeLot(m_cfg.fixedLot));

      double balance = AccountInfoDouble(ACCOUNT_BALANCE);
      double riskMoney = balance * (m_cfg.riskPercent / 100.0);
      if(riskMoney <= 0.0)
         return(NormalizeLot(m_cfg.fixedLot));

      double testProfit = 0.0;
      ENUM_ORDER_TYPE oType = isBuy ? ORDER_TYPE_BUY : ORDER_TYPE_SELL;
      if(OrderCalcProfit(oType, m_cfg.symbol, 1.0, entryPrice, slPrice, testProfit) && testProfit < -1e-6)
      {
         double lossPerLot = MathAbs(testProfit);
         return(NormalizeLot(riskMoney / lossPerLot));
      }

      // 若 OrderCalcProfit 不可用则按 TickSize / TickValue 回退推算
      double tickSize  = SymbolInfoDouble(m_cfg.symbol, SYMBOL_TRADE_TICK_SIZE);
      double tickValue = SymbolInfoDouble(m_cfg.symbol, SYMBOL_TRADE_TICK_VALUE_LOSS);
      if(tickValue <= 0.0)
         tickValue = SymbolInfoDouble(m_cfg.symbol, SYMBOL_TRADE_TICK_VALUE);
      double dist = MathAbs(entryPrice - slPrice);
      if(tickSize > 0.0 && tickValue > 0.0 && dist > 0.0)
      {
         double lossPerLot = (dist / tickSize) * tickValue;
         if(lossPerLot > 0.0)
            return(NormalizeLot(riskMoney / lossPerLot));
      }

      return(NormalizeLot(m_cfg.fixedLot));
   }

   /// @brief 统计本 EA（匹配 symbol 与 magic）当前持仓数。
   int CountPositions(const int dirFilter = 0) const
   {
      int cnt = 0;
      for(int i = PositionsTotal() - 1; i >= 0; i--)
      {
         ulong ticket = PositionGetTicket(i);
         if(ticket == 0) continue;
         if(PositionGetString(POSITION_SYMBOL) != m_cfg.symbol) continue;
         if(PositionGetInteger(POSITION_MAGIC) != (long)m_cfg.magic) continue;
         ENUM_POSITION_TYPE pType = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
         if(dirFilter == 1 && pType != POSITION_TYPE_BUY) continue;
         if(dirFilter == -1 && pType != POSITION_TYPE_SELL) continue;
         cnt++;
      }
      return(cnt);
   }

   /// @brief 检查当前品种在给定服务器时刻是否处于允许交易的交易时段 (SymbolInfoSessionTrade)。
   bool IsTradeSessionOpen(const datetime serverTime) const
   {
      if(serverTime <= 0)
         return(false);

      MqlDateTime st;
      TimeToStruct(serverTime, st);
      long secOfDay = (long)st.hour * 3600 + (long)st.min * 60 + (long)st.sec;

      // 检查整个星期是否配置了任意交易时段（若券商完全未配交易时段则不做拦截）
      datetime probeFrom = 0, probeTo = 0;
      if(!SymbolInfoSessionTrade(m_cfg.symbol, (ENUM_DAY_OF_WEEK)st.day_of_week, 0, probeFrom, probeTo))
      {
         for(int d = 0; d < 7; d++)
         {
            datetime df = 0, dt = 0;
            if(SymbolInfoSessionTrade(m_cfg.symbol, (ENUM_DAY_OF_WEEK)d, 0, df, dt))
               return(false); // 其他工作日有交易时段，说明当天（如周六）休市
         }
         return(true);
      }

      for(uint idx = 0; idx < 16; idx++)
      {
         datetime fromT = 0, toT = 0;
         if(!SymbolInfoSessionTrade(m_cfg.symbol, (ENUM_DAY_OF_WEEK)st.day_of_week, idx, fromT, toT))
            break;
         long fromSec = (long)fromT;
         long toSec   = (long)toT;
         if(fromSec > 86400) fromSec %= 86400;
         if(toSec > 86400)
         {
            toSec %= 86400;
            if(toSec == 0) toSec = 86400;
         }
         if(secOfDay >= fromSec && secOfDay < toSec)
            return(true);
      }
      return(false);
   }

   /// @brief 平掉指定方向（1=多，-1=空，0=全部）的本 EA 持仓。
   bool ClosePositions(const int dirFilter, const string reasonTag)
   {
      ulong tickets[];
      int count = 0;
      for(int i = PositionsTotal() - 1; i >= 0; i--)
      {
         ulong ticket = PositionGetTicket(i);
         if(ticket == 0) continue;
         if(PositionGetString(POSITION_SYMBOL) != m_cfg.symbol) continue;
         if(PositionGetInteger(POSITION_MAGIC) != (long)m_cfg.magic) continue;
         ENUM_POSITION_TYPE pType = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
         if(dirFilter == 1 && pType != POSITION_TYPE_BUY) continue;
         if(dirFilter == -1 && pType != POSITION_TYPE_SELL) continue;
         ArrayResize(tickets, count + 1);
         tickets[count++] = ticket;
      }
      if(count == 0)
         return(true);
      if(!IsTradeSessionOpen(TimeCurrent()))
         return(false);

      bool allOk = true;
      for(int j = 0; j < count; j++)
      {
         ResetLastError();
         bool ok = m_trade.PositionClose(tickets[j], (ulong)MathMax(m_cfg.slippagePoints, 0));
         uint rc = m_trade.ResultRetcode();
         if(!ok || (rc != TRADE_RETCODE_DONE && rc != TRADE_RETCODE_DONE_PARTIAL && rc != TRADE_RETCODE_PLACED))
         {
            PrintFormat("[%s] 平仓失败 ticket=%I64u retcode=%u(%s) err=%d",
                        reasonTag, tickets[j], rc, m_trade.ResultRetcodeDescription(), GetLastError());
            allOk = false;
         }
         else if(m_cfg.verboseLog)
         {
            PrintFormat("[%s] 平仓成功 ticket=%I64u retcode=%u", reasonTag, tickets[j], rc);
         }
      }
      return(allOk);
   }

   /// @brief 执行单笔市价开仓（内含权限、点差、反向平仓、StopsLevel 合规与保证金校验）。
   bool OpenMarketOrder(const bool isBuy,
                        double slPrice,
                        double tpPrice,
                        const string commentText)
   {
      if(!TerminalInfoInteger(TERMINAL_CONNECTED) && !MQLInfoInteger(MQL_TESTER))
         return(false);
      if(!TerminalInfoInteger(TERMINAL_TRADE_ALLOWED) || !MQLInfoInteger(MQL_TRADE_ALLOWED))
         return(false);
      if(!AccountInfoInteger(ACCOUNT_TRADE_ALLOWED) || !AccountInfoInteger(ACCOUNT_TRADE_EXPERT))
         return(false);

      long tradeMode = SymbolInfoInteger(m_cfg.symbol, SYMBOL_TRADE_MODE);
      if(tradeMode == SYMBOL_TRADE_MODE_DISABLED || tradeMode == SYMBOL_TRADE_MODE_CLOSEONLY)
         return(false);

      datetime nowTime = TimeCurrent();
      if(!IsTradeSessionOpen(nowTime))
         return(false);

      RefreshDayCounter(nowTime);
      if(m_cfg.maxTradesPerDay > 0 && m_tradesToday >= m_cfg.maxTradesPerDay)
         return(false);

      if(m_cfg.closeOppositeSignal)
      {
         int oppDir = isBuy ? -1 : 1;
         if(CountPositions(oppDir) > 0)
            ClosePositions(oppDir, "反向信号平仓");
      }

      if(CountPositions(0) >= m_cfg.maxOpenPositions)
         return(false);

      MqlTick tick;
      if(!SymbolInfoTick(m_cfg.symbol, tick) || tick.bid <= 0.0 || tick.ask <= 0.0)
         return(false);

      double point = SymbolInfoDouble(m_cfg.symbol, SYMBOL_POINT);
      if(point <= 0.0)
         return(false);

      double spreadPts = (tick.ask - tick.bid) / point;
      if(m_cfg.maxSpreadPoints > 0.0 && spreadPts > m_cfg.maxSpreadPoints)
      {
         if(m_cfg.verboseLog)
            PrintFormat("[交易执行] 点差过大跳过开仓：%.1f pts > %.1f pts", spreadPts, m_cfg.maxSpreadPoints);
         return(false);
      }

      double entryPrice = isBuy ? tick.ask : tick.bid;
      double stopLevelPts = (double)SymbolInfoInteger(m_cfg.symbol, SYMBOL_TRADE_STOPS_LEVEL);
      double minDist = MathMax((stopLevelPts + 5.0) * point, point * 2.0);

      // 规范并校准止损与止盈合法性（确保满足 StopsLevel 与方向性）
      if(slPrice > 0.0)
      {
         slPrice = NormalizePrice(slPrice);
         if(isBuy)
         {
            if(slPrice >= tick.bid - minDist)
               slPrice = NormalizePrice(tick.bid - minDist);
            if(slPrice <= 0.0)
               return(false);
         }
         else
         {
            if(slPrice <= tick.ask + minDist)
               slPrice = NormalizePrice(tick.ask + minDist);
         }
      }

      if(tpPrice > 0.0)
      {
         tpPrice = NormalizePrice(tpPrice);
         if(isBuy)
         {
            if(tpPrice <= tick.ask + minDist)
               tpPrice = NormalizePrice(tick.ask + minDist);
         }
         else
         {
            if(tpPrice >= tick.bid - minDist)
               tpPrice = NormalizePrice(tick.bid - minDist);
            if(tpPrice <= 0.0)
               tpPrice = 0.0;
         }
      }

      double lots = ComputeOrderLot(isBuy, entryPrice, slPrice);
      if(lots <= 0.0)
         return(false);

      double reqMargin = 0.0;
      double freeMargin = AccountInfoDouble(ACCOUNT_MARGIN_FREE);
      ENUM_ORDER_TYPE oType = isBuy ? ORDER_TYPE_BUY : ORDER_TYPE_SELL;
      if(OrderCalcMargin(oType, m_cfg.symbol, lots, entryPrice, reqMargin) && reqMargin > freeMargin)
      {
         if(m_cfg.verboseLog)
            PrintFormat("[交易执行] 保证金不足跳过开仓：need=%.2f free=%.2f lots=%.2f", reqMargin, freeMargin, lots);
         return(false);
      }

      ResolveFilling();
      ResetLastError();
      bool sent = isBuy
                  ? m_trade.Buy(lots, m_cfg.symbol, 0.0, slPrice, tpPrice, commentText)
                  : m_trade.Sell(lots, m_cfg.symbol, 0.0, slPrice, tpPrice, commentText);
      uint rc = m_trade.ResultRetcode();
      if(!sent || (rc != TRADE_RETCODE_DONE && rc != TRADE_RETCODE_DONE_PARTIAL && rc != TRADE_RETCODE_PLACED))
      {
         if(m_cfg.verboseLog)
            PrintFormat("[交易执行] 开仓失败 %s lots=%.2f sl=%.5f tp=%.5f retcode=%u(%s) err=%d",
                        isBuy ? "BUY" : "SELL", lots, slPrice, tpPrice, rc, m_trade.ResultRetcodeDescription(), GetLastError());
         return(false);
      }

      m_tradesToday++;
      if(m_cfg.verboseLog)
      {
         PrintFormat("[交易执行] 开仓成功 %s symbol=%s lots=%.2f entry≈%.5f sl=%.5f tp=%.5f comment=%s",
                     isBuy ? "BUY" : "SELL", m_cfg.symbol, lots, entryPrice, slPrice, tpPrice, commentText);
      }
      return(true);
   }

   /// @brief 在每个 Tick 上维护本 EA 持仓的保本移损与盈利移动止损。
   void ManageOpenPositions()
   {
      if(!m_cfg.useBreakeven && !m_cfg.useTrailingStop)
         return;
      if(!IsTradeSessionOpen(TimeCurrent()))
         return;

      MqlTick tick;
      if(!SymbolInfoTick(m_cfg.symbol, tick) || tick.bid <= 0.0 || tick.ask <= 0.0)
         return;

      double point = SymbolInfoDouble(m_cfg.symbol, SYMBOL_POINT);
      if(point <= 0.0)
         return;

      double stopLevelPts = (double)SymbolInfoInteger(m_cfg.symbol, SYMBOL_TRADE_STOPS_LEVEL);
      double freezeLevelPts = (double)SymbolInfoInteger(m_cfg.symbol, SYMBOL_TRADE_FREEZE_LEVEL);
      double minStopDist = MathMax((stopLevelPts + 5.0) * point, (freezeLevelPts + 5.0) * point);

      for(int i = PositionsTotal() - 1; i >= 0; i--)
      {
         ulong ticket = PositionGetTicket(i);
         if(ticket == 0) continue;
         if(PositionGetString(POSITION_SYMBOL) != m_cfg.symbol) continue;
         if(PositionGetInteger(POSITION_MAGIC) != (long)m_cfg.magic) continue;

         ENUM_POSITION_TYPE pType = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
         double openPrice = PositionGetDouble(POSITION_PRICE_OPEN);
         double curSl     = PositionGetDouble(POSITION_SL);
         double curTp     = PositionGetDouble(POSITION_TP);
         bool   isBuy     = (pType == POSITION_TYPE_BUY);
         double targetSl  = curSl;

         // 1) 保本处理（基于初始止损或开仓至今盈利点数与触发倍数）
         if(m_cfg.useBreakeven && curSl > 0.0 && m_cfg.breakevenTriggerRR > 0.0)
         {
            double riskDist = isBuy ? (openPrice - curSl) : (curSl - openPrice);
            if(riskDist > point)
            {
               double curGain = isBuy ? (tick.bid - openPrice) : (openPrice - tick.ask);
               if(curGain >= riskDist * m_cfg.breakevenTriggerRR)
               {
                  double beSl = isBuy
                                ? (openPrice + m_cfg.breakevenOffsetPts * point)
                                : (openPrice - m_cfg.breakevenOffsetPts * point);
                  beSl = NormalizePrice(beSl);
                  if(isBuy && (targetSl <= 0.0 || beSl > targetSl + point))
                     targetSl = beSl;
                  if(!isBuy && (targetSl <= 0.0 || beSl < targetSl - point))
                     targetSl = beSl;
               }
            }
         }

         // 2) 移动止损处理
         if(m_cfg.useTrailingStop && m_cfg.trailingDistPts > 0.0)
         {
            double startDist = MathMax(m_cfg.trailingStartPts, 0.0) * point;
            double trailDist = m_cfg.trailingDistPts * point;
            double stepDist  = MathMax(m_cfg.trailingStepPts, 1.0) * point;

            if(isBuy)
            {
               if((tick.bid - openPrice) >= startDist)
               {
                  double candSl = NormalizePrice(tick.bid - trailDist);
                  if(candSl > openPrice - trailDist && (targetSl <= 0.0 || candSl >= targetSl + stepDist))
                     targetSl = candSl;
               }
            }
            else
            {
               if((openPrice - tick.ask) >= startDist)
               {
                  double candSl = NormalizePrice(tick.ask + trailDist);
                  if(candSl > 0.0 && (targetSl <= 0.0 || candSl <= targetSl - stepDist))
                     targetSl = candSl;
               }
            }
         }

         // 合法性与最小变动检验
         if(targetSl <= 0.0)
            continue;
         if(curSl > 0.0 && MathAbs(targetSl - curSl) < point * 0.5)
            continue;
         if(isBuy && (targetSl >= tick.bid - minStopDist || (curSl > 0.0 && targetSl <= curSl)))
            continue;
         if(!isBuy && (targetSl <= tick.ask + minStopDist || (curSl > 0.0 && targetSl >= curSl)))
            continue;

         if(!m_trade.PositionModify(ticket, targetSl, curTp))
         {
            if(m_cfg.verboseLog)
               PrintFormat("[风控] 修改止损失败 ticket=%I64u targetSl=%.5f retcode=%u(%s)",
                           ticket, targetSl, m_trade.ResultRetcode(), m_trade.ResultRetcodeDescription());
         }
      }
   }
};

#endif // FTS_ICT_COMMON_TRADE_EXECUTOR_MQH
//+------------------------------------------------------------------+
