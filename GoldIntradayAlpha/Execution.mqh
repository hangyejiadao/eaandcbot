// 执行层：品种属性校验、价格与手数规范化、快照批量平仓与风控下单。
#ifndef GIA_EXECUTION_MQH
#define GIA_EXECUTION_MQH

#include <Trade/Trade.mqh>
#include "State.mqh"

/// @brief 黄金日内多因子策略交易执行类，封装核心与时段模块 CTrade 实例、持仓查询、风控校验与下单平仓。
class CGiaExecution
{
private:
   /// @brief 只读策略配置对象指针，由 Configure 方法注入。
   const CGiaConfig *m_config;

   /// @brief 核心亚盘突破策略交易执行对象（魔术码 = InpMagicNumber）。
   CTrade            m_coreTrade;

   /// @brief 可选时段微结构模块交易执行对象（魔术码 = InpMagicNumber + 1）。
   CTrade            m_todTrade;

   /// @brief 基于稳定 ticket 快照安全平掉当前品种下指定魔术码的所有持仓（允许过滤持有超时）。
   /// @param trader 用于发送平仓指令的 CTrade 对象引用。
   /// @param magic 待平仓的策略魔术码。
   /// @param min_age_seconds 最少持有秒数（单位：秒；0 表示不限制持仓时长，全部平仓）。
   /// @param reason_tag 日志标识文本。
   /// @return 全部目标持仓均平仓成功或无需平仓时返回 true，存在平仓失败返回 false。
   /// @note 批量平仓非原子事务，先收集稳定 ticket 快照再逐笔平仓并校验返回码。
   bool ClosePositionsByMagic(CTrade &trader, const ulong magic, const int min_age_seconds, const string reason_tag)
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return(false);

      string   symbol = m_config.Symbol();
      ulong    tickets[];
      int      count = 0;
      datetime now_t = TimeCurrent();

      for(int i = PositionsTotal() - 1; i >= 0; i--)
      {
         ulong ticket = PositionGetTicket(i);
         if(ticket == 0)
            continue;
         if(PositionGetString(POSITION_SYMBOL) != symbol)
            continue;
         if(PositionGetInteger(POSITION_MAGIC) != (long)magic)
            continue;
         if(min_age_seconds > 0)
         {
            datetime open_t = (datetime)PositionGetInteger(POSITION_TIME);
            if((now_t - open_t) < min_age_seconds)
               continue;
         }
         ArrayResize(tickets, count + 1);
         tickets[count] = ticket;
         count++;
      }

      if(count == 0)
         return(true);

      int  slippage = m_config.SlippagePoints();
      bool verbose  = m_config.EnableVerboseLog();
      bool all_ok   = true;
      for(int j = 0; j < count; j++)
      {
         ResetLastError();
         bool ok = trader.PositionClose(tickets[j], slippage);
         uint rc = trader.ResultRetcode();
         if(!ok || (rc != TRADE_RETCODE_DONE && rc != TRADE_RETCODE_PLACED))
         {
            int err = GetLastError();
            PrintFormat("平仓失败[%s]：symbol=%s ticket=%I64u magic=%I64u retcode=%u(%s) err=%d",
                        reason_tag, symbol, tickets[j], magic, rc, trader.ResultRetcodeDescription(), err);
            all_ok = false;
         }
         else if(verbose)
         {
            PrintFormat("平仓成功[%s]：symbol=%s ticket=%I64u magic=%I64u retcode=%u",
                        reason_tag, symbol, tickets[j], magic, rc);
         }
      }
      return(all_ok);
   }

   /// @brief 校验交易权限、点差、StopsLevel 与可用保证金并执行市价开仓。
   /// @param trader 用于下单的 CTrade 对象引用。
   /// @param is_buy true 为买入做多，false 为卖出做空。
   /// @param lots 请求手数（单位：手，方法内部会再次规范化）。
   /// @param stop_dist 止损距离（单位：报价美元，<=0 表示不设止损）。
   /// @param take_dist 止盈距离（单位：报价美元，<=0 表示不设止盈）。
   /// @param comment_text 订单注释文本。
   /// @return 下单请求被服务器接受/成交时返回 true，校验不通过或失败返回 false。
   bool ExecuteMarketOrder(CTrade &trader, const bool is_buy, const double lots,
                           const double stop_dist, const double take_dist, const string comment_text)
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return(false);

      string symbol  = m_config.Symbol();
      bool   verbose = m_config.EnableVerboseLog();

      if(!TerminalInfoInteger(TERMINAL_TRADE_ALLOWED) || !MQLInfoInteger(MQL_TRADE_ALLOWED))
      {
         if(verbose)
            PrintFormat("交易未授权，跳过下单：symbol=%s", symbol);
         return(false);
      }

      long trade_mode = SymbolInfoInteger(symbol, SYMBOL_TRADE_MODE);
      if(trade_mode == SYMBOL_TRADE_MODE_DISABLED || trade_mode == SYMBOL_TRADE_MODE_CLOSEONLY)
         return(false);

      MqlTick tick;
      ResetLastError();
      if(!SymbolInfoTick(symbol, tick) || tick.bid <= 0.0 || tick.ask <= 0.0)
         return(false);

      double spread     = tick.ask - tick.bid;
      double max_spread = m_config.MaxSpreadPrice();
      if(spread > max_spread)
      {
         if(verbose)
            PrintFormat("点差过大跳过开仓：symbol=%s spread=%.3f > max=%.3f", symbol, spread, max_spread);
         return(false);
      }

      double norm_lots = NormalizeLots(lots);
      double point     = SymbolInfoDouble(symbol, SYMBOL_POINT);
      long   stops_lvl = SymbolInfoInteger(symbol, SYMBOL_TRADE_STOPS_LEVEL);
      double min_lvl   = (double)stops_lvl * point;

      double entry_price = is_buy ? tick.ask : tick.bid;
      double sl = 0.0;
      double tp = 0.0;

      if(stop_dist > 0.0)
      {
         double eff_sl = MathMax(stop_dist, min_lvl + 2.0 * point);
         sl = NormalizePrice(is_buy ? (entry_price - eff_sl) : (entry_price + eff_sl));
      }
      if(take_dist > 0.0)
      {
         double eff_tp = MathMax(take_dist, min_lvl + 2.0 * point);
         tp = NormalizePrice(is_buy ? (entry_price + eff_tp) : (entry_price - eff_tp));
      }

      // 保证金预检，防止资金不足频繁触发错误码。
      ENUM_ORDER_TYPE otype = is_buy ? ORDER_TYPE_BUY : ORDER_TYPE_SELL;
      double req_margin = 0.0;
      if(OrderCalcMargin(otype, symbol, norm_lots, entry_price, req_margin))
      {
         double free_margin = AccountInfoDouble(ACCOUNT_MARGIN_FREE);
         if(req_margin > free_margin)
         {
            PrintFormat("可用保证金不足跳过：symbol=%s req=%.2f free=%.2f", symbol, req_margin, free_margin);
            return(false);
         }
      }

      ResetLastError();
      bool ok = is_buy
                ? trader.Buy(norm_lots, symbol, entry_price, sl, tp, comment_text)
                : trader.Sell(norm_lots, symbol, entry_price, sl, tp, comment_text);

      uint rc = trader.ResultRetcode();
      if(!ok || (rc != TRADE_RETCODE_DONE && rc != TRADE_RETCODE_PLACED))
      {
         int err = GetLastError();
         PrintFormat("开仓失败：symbol=%s dir=%s lots=%.2f sl=%.3f tp=%.3f retcode=%u(%s) err=%d",
                     symbol, (is_buy ? "BUY" : "SELL"), norm_lots, sl, tp, rc, trader.ResultRetcodeDescription(), err);
         return(false);
      }

      if(verbose)
      {
         PrintFormat("开仓成交：symbol=%s dir=%s lots=%.2f price=%.3f sl=%.3f tp=%.3f retcode=%u",
                     symbol, (is_buy ? "BUY" : "SELL"), norm_lots, entry_price, sl, tp, rc);
      }
      return(true);
   }

public:
   /// @brief 构造交易执行对象并将配置指针初始化为空。
   CGiaExecution()
      : m_config(NULL)
   {
   }

   /// @brief 绑定策略配置对象并初始化核心与时段模块 CTrade 的魔术码及允许滑点。
   /// @param config 已初始化的只读策略配置对象引用。
   void Configure(const CGiaConfig &config)
   {
      m_config = GetPointer(config);
      m_coreTrade.SetExpertMagicNumber(config.MagicNumber());
      m_coreTrade.SetDeviationInPoints(config.SlippagePoints());
      m_todTrade.SetExpertMagicNumber(config.TodMagicNumber());
      m_todTrade.SetDeviationInPoints(config.SlippagePoints());
   }

   /// @brief 将数值限制在指定上下限范围内。
   /// @param value 待限制的原始数值。
   /// @param min_val 允许下限（与 value 同单位）。
   /// @param max_val 允许上限（与 value 同单位）。
   /// @return 限制后的数值。
   static double Clamp(const double value, const double min_val, const double max_val)
   {
      return(MathMax(min_val, MathMin(max_val, value)));
   }

   /// @brief 按当前交易品种小数位数规范化价格。
   /// @param price 原始报价价格。
   /// @return 规范化后的报价价格。
   double NormalizePrice(const double price) const
   {
      string symbol = (CheckPointer(m_config) != POINTER_INVALID) ? m_config.Symbol() : _Symbol;
      int    digits = (int)SymbolInfoInteger(symbol, SYMBOL_DIGITS);
      return(NormalizeDouble(price, digits));
   }

   /// @brief 按当前交易品种最小手数、最大手数与步长规范化手数。
   /// @param requested 请求手数（单位：手）。
   /// @return 满足交易所约束的规范化手数（单位：手）。
   double NormalizeLots(const double requested) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return(0.0);

      string symbol  = m_config.Symbol();
      double min_vol = SymbolInfoDouble(symbol, SYMBOL_VOLUME_MIN);
      double max_vol = SymbolInfoDouble(symbol, SYMBOL_VOLUME_MAX);
      double step    = SymbolInfoDouble(symbol, SYMBOL_VOLUME_STEP);
      if(step <= 0.0)
         step = 0.01;

      double lower = MathMax(min_vol, m_config.MinLot());
      double upper = MathMin(max_vol, m_config.MaxLot());
      if(lower > upper)
         lower = min_vol;

      double lots = MathFloor(requested / step) * step;
      lots = MathMax(lower, MathMin(upper, lots));

      int    lot_digits = 0;
      double probe      = step;
      while(lot_digits < 8 && MathAbs(probe - MathRound(probe)) > 1e-8)
      {
         probe *= 10.0;
         lot_digits++;
      }
      return(NormalizeDouble(lots, lot_digits));
   }

   /// @brief 根据手数模式与止损价格距离计算规范化下单手数。
   /// @param stop_distance 止损距离（单位：报价美元），SizeMode=0 时用于反推手数。
   /// @return 规范化后的下单手数（单位：手）。
   double CalcOrderLots(const double stop_distance) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return(0.0);
      if(m_config.SizeMode() == 1)
         return(NormalizeLots(m_config.FixedLot()));

      double equity     = AccountInfoDouble(ACCOUNT_EQUITY);
      double risk_money = equity * m_config.RiskPercent() / 100.0;
      if(risk_money <= 0.0 || stop_distance <= 0.0)
         return(NormalizeLots(m_config.MinLot()));

      string symbol    = m_config.Symbol();
      double tick_size = SymbolInfoDouble(symbol, SYMBOL_TRADE_TICK_SIZE);
      double tick_val  = SymbolInfoDouble(symbol, SYMBOL_TRADE_TICK_VALUE);
      if(tick_val <= 0.0)
      {
         double contract = SymbolInfoDouble(symbol, SYMBOL_TRADE_CONTRACT_SIZE);
         tick_val = contract * tick_size;
      }
      if(tick_size <= 0.0 || tick_val <= 0.0)
         return(NormalizeLots(m_config.MinLot()));

      double risk_per_lot = (stop_distance / tick_size) * tick_val;
      if(risk_per_lot <= 0.0 || !MathIsValidNumber(risk_per_lot))
         return(NormalizeLots(m_config.MinLot()));

      return(NormalizeLots(risk_money / risk_per_lot));
   }

   /// @brief 检查当前品种与指定魔术码是否存在持仓。
   /// @param magic 待检索的策略魔术码。
   /// @return 存在匹配持仓时返回 true，否则返回 false。
   bool HasPositionByMagic(const ulong magic) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return(false);

      string symbol = m_config.Symbol();
      for(int i = PositionsTotal() - 1; i >= 0; i--)
      {
         ulong ticket = PositionGetTicket(i);
         if(ticket == 0)
            continue;
         if(PositionGetString(POSITION_SYMBOL) == symbol &&
            PositionGetInteger(POSITION_MAGIC) == (long)magic)
            return(true);
      }
      return(false);
   }

   /// @brief 检查核心策略魔术码在当前品种下是否存在未平仓持仓。
   /// @return 存在核心策略持仓时返回 true，否则返回 false。
   bool HasCorePosition() const
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return(false);
      return(HasPositionByMagic(m_config.MagicNumber()));
   }

   /// @brief 检查可选时段微结构模块魔术码在当前品种下是否存在未平仓持仓。
   /// @return 存在时段模块持仓时返回 true，否则返回 false。
   bool HasTodPosition() const
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return(false);
      return(HasPositionByMagic(m_config.TodMagicNumber()));
   }

   /// @brief 检查当日（自 00:00:00 起）历史成交中是否已出现过指定魔术码的开仓，防重启重复下单。
   /// @param magic 策略魔术码。
   /// @param day_start 当日 00:00:00 时间戳（单位：秒）。
   /// @return 今日已存在开仓成交或当前持仓时返回 true，否则返回 false。
   bool HasTradedToday(const ulong magic, const datetime day_start) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return(false);
      if(HasPositionByMagic(magic))
         return(true);

      ResetLastError();
      if(!HistorySelect(day_start, TimeCurrent() + 60))
      {
         int err = GetLastError();
         if(m_config.EnableVerboseLog())
            PrintFormat("HistorySelect 查询失败：day_start=%s err=%d", TimeToString(day_start), err);
         return(false);
      }

      string symbol = m_config.Symbol();
      int    deals  = HistoryDealsTotal();
      for(int i = deals - 1; i >= 0; i--)
      {
         ulong deal_ticket = HistoryDealGetTicket(i);
         if(deal_ticket == 0)
            continue;
         if(HistoryDealGetString(deal_ticket, DEAL_SYMBOL) != symbol)
            continue;
         if(HistoryDealGetInteger(deal_ticket, DEAL_MAGIC) != (long)magic)
            continue;
         long entry_type = HistoryDealGetInteger(deal_ticket, DEAL_ENTRY);
         if(entry_type == DEAL_ENTRY_IN || entry_type == DEAL_ENTRY_INOUT)
            return(true);
      }
      return(false);
   }

   /// @brief 检查核心策略当日是否已有开仓记录或当前持仓。
   /// @param day_start 当日 00:00:00 时间戳（单位：秒）。
   /// @return 今日已开仓或持有核心仓位时返回 true，否则返回 false。
   bool HasCoreTradedToday(const datetime day_start) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return(false);
      return(HasTradedToday(m_config.MagicNumber(), day_start));
   }

   /// @brief 平掉当前品种下核心策略魔术码的目标持仓。
   /// @param min_age_seconds 最少持有秒数（单位：秒；0 表示全部平仓）。
   /// @param reason_tag 日志标识文本。
   /// @return 全部目标持仓均平仓成功或无需平仓时返回 true，否则返回 false。
   bool CloseCorePositions(const int min_age_seconds, const string reason_tag)
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return(false);
      return(ClosePositionsByMagic(m_coreTrade, m_config.MagicNumber(), min_age_seconds, reason_tag));
   }

   /// @brief 平掉当前品种下可选时段微结构模块魔术码的到期持仓。
   /// @param min_age_seconds 最少持有秒数（单位：秒；0 表示全部平仓）。
   /// @param reason_tag 日志标识文本。
   /// @return 全部目标持仓均平仓成功或无需平仓时返回 true，否则返回 false。
   bool CloseTodPositions(const int min_age_seconds, const string reason_tag)
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return(false);
      return(ClosePositionsByMagic(m_todTrade, m_config.TodMagicNumber(), min_age_seconds, reason_tag));
   }

   /// @brief 使用核心策略交易通道执行市价开仓。
   /// @param is_buy true 为买入做多，false 为卖出做空。
   /// @param lots 请求手数（单位：手）。
   /// @param stop_dist 止损距离（单位：报价美元，<=0 表示不设止损）。
   /// @param take_dist 止盈距离（单位：报价美元，<=0 表示不设止盈）。
   /// @param comment_text 订单注释文本。
   /// @return 下单请求被服务器接受/成交时返回 true，否则返回 false。
   bool ExecuteCoreOrder(const bool is_buy, const double lots,
                         const double stop_dist, const double take_dist, const string comment_text)
   {
      return(ExecuteMarketOrder(m_coreTrade, is_buy, lots, stop_dist, take_dist, comment_text));
   }

   /// @brief 使用可选时段微结构模块交易通道执行市价开仓。
   /// @param is_buy true 为买入做多，false 为卖出做空。
   /// @param lots 请求手数（单位：手）。
   /// @param stop_dist 止损距离（单位：报价美元，<=0 表示不设止损）。
   /// @param take_dist 止盈距离（单位：报价美元，<=0 表示不设止盈）。
   /// @param comment_text 订单注释文本。
   /// @return 下单请求被服务器接受/成交时返回 true，否则返回 false。
   bool ExecuteTodOrder(const bool is_buy, const double lots,
                        const double stop_dist, const double take_dist, const string comment_text)
   {
      return(ExecuteMarketOrder(m_todTrade, is_buy, lots, stop_dist, take_dist, comment_text));
   }
};

#endif
