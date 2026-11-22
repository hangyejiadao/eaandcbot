//+------------------------------------------------------------------+
//|                                                    Execution.mqh |
//|  网格 EA 执行层：封装持仓统计、手数规范化、下单平仓及结果登记类   |
//+------------------------------------------------------------------+
#ifndef GRIDEA_EXECUTION_MQH
#define GRIDEA_EXECUTION_MQH

#include <Trade\Trade.mqh>
#include "State.mqh"

/// @brief 网格 EA 交易执行类，封装 CTrade 交易请求、持仓篮子统计、手数规范化及连续失败停机保护。
class CGridExecution
{
private:
   /// @brief MQL5 标准交易执行对象，由 Configure 配置魔术号与滑点。
   CTrade             m_trade;

   /// @brief 只读策略配置对象指针，由 Configure 注入。
   const CGridConfig *m_config;

   /// @brief 运行状态对象指针（用于更新连续失败计数与停机标志并持久化），由 Configure 注入。
   CGridState        *m_state;

   /// @brief 登记单次交易请求结果：成功时清零连续失败计数，连续失败达上限时触发停机并持久化。
   /// @param ok 本次交易请求是否被视为成功。
   /// @param action 交易动作描述（用于日志排查，如“开多”“开空”“平仓”）。
   /// @return 交易成功返回 true，失败返回 false。
   /// @note 副作用：更新 CGridState 连续失败计数；当连续失败次数达到 GRID_MAX_CONSECUTIVE_FAILURES 时置停机标志为 true 并保存状态。
   bool RegisterTradeResult(const bool ok, const string action)
   {
      if(CheckPointer(m_config) == POINTER_INVALID || CheckPointer(m_state) == POINTER_INVALID)
         return false;

      if(ok)
      {
         m_state.ResetFailCount();
         return true;
      }

      int failCount = m_state.IncrementFailCount();
      PrintFormat("GridEa交易失败：%s symbol=%s magic=%I64d retcode=%u %s（连续失败%d次）",
                  action, m_config.Symbol(), m_config.Magic(),
                  m_trade.ResultRetcode(), m_trade.ResultRetcodeDescription(), failCount);
      if(failCount >= GRID_MAX_CONSECUTIVE_FAILURES)
      {
         m_state.SetHalted(true);
         m_state.Save();
         Print("GridEa连续3次交易失败，已停机，请人工检查后重启");
      }
      return false;
   }

public:
   /// @brief 构造交易执行对象并将依赖指针初始化为空。
   CGridExecution()
      : m_config(NULL),
        m_state(NULL)
   {
   }

   /// @brief 绑定策略配置与运行状态对象，并初始化 CTrade 魔术号、最大滑点及品种自适应成交模式。
   /// @param config 策略配置对象引用。
   /// @param state 运行状态对象引用。
   /// @note 按品种自动选择 FOK/IOC 成交模式；若两者均未声明则回退为 ORDER_FILLING_RETURN。
   void Configure(const CGridConfig &config, CGridState &state)
   {
      m_config = GetPointer(config);
      m_state  = GetPointer(state);
      m_trade.SetExpertMagicNumber(config.Magic());
      m_trade.SetDeviationInPoints(GRID_TRADE_DEVIATION_POINTS);
      if(!m_trade.SetTypeFillingBySymbol(config.Symbol()))
         m_trade.SetTypeFilling(ORDER_FILLING_RETURN);
   }

   /// @brief 统计当前品种、本 EA 魔术号下某一方向（多头或空头）的全部持仓篮子信息。
   /// @param type 持仓方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @return 汇总后的单侧持仓统计结构体；无持仓时各字段为 0。
   SideStats CollectSideStats(const ENUM_POSITION_TYPE type) const
   {
      SideStats s;
      s.Reset();
      if(CheckPointer(m_config) == POINTER_INVALID)
         return s;

      string symbol = m_config.Symbol();
      long   magic  = m_config.Magic();
      double weighted = 0.0;

      for(int i = PositionsTotal() - 1; i >= 0; i--)
      {
         ulong ticket = PositionGetTicket(i);
         if(ticket == 0)
            continue;
         if(PositionGetString(POSITION_SYMBOL) != symbol)
            continue;
         if(PositionGetInteger(POSITION_MAGIC) != magic)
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

   /// @brief 收集当前品种、本 EA 魔术号下某一方向的全部持仓明细快照列表。
   /// @param type 持仓方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @param items 输出持仓明细快照动态数组（每次调用都会先重置为实际数量）。
   /// @return 收集到的持仓笔数（单位：笔）。
   int CollectSidePositions(const ENUM_POSITION_TYPE type, PositionSnapshot &items[]) const
   {
      ArrayResize(items, 0);
      if(CheckPointer(m_config) == POINTER_INVALID)
         return 0;

      string symbol = m_config.Symbol();
      long   magic  = m_config.Magic();
      int    count  = 0;

      for(int i = PositionsTotal() - 1; i >= 0; i--)
      {
         ulong ticket = PositionGetTicket(i);
         if(ticket == 0)
            continue;
         if(PositionGetString(POSITION_SYMBOL) != symbol)
            continue;
         if(PositionGetInteger(POSITION_MAGIC) != magic)
            continue;
         if((ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE) != type)
            continue;

         ArrayResize(items, count + 1);
         items[count].ticket = ticket;
         items[count].type   = type;
         items[count].lots   = PositionGetDouble(POSITION_VOLUME);
         items[count].open   = PositionGetDouble(POSITION_PRICE_OPEN);
         items[count].profit = PositionGetDouble(POSITION_PROFIT) + PositionGetDouble(POSITION_SWAP);
         count++;
      }
      return count;
   }

   /// @brief 按稳定的持仓 ticket 列表逐笔执行平仓，并登记每笔交易结果（支持部分成功语义）。
   /// @param tickets 待平仓的稳定持仓 ticket 数组。
   /// @param action 交易动作描述（用于失败日志排查，如“平仓”“对冲平仓”）。
   /// @return 实际平仓成功的持仓笔数（单位：笔）。
   /// @note 批量平仓非原子事务，单笔失败会递增连续失败计数并继续处理后续 ticket，连续失败达上限时触发停机。
   int CloseTickets(const ulong &tickets[], const string action)
   {
      int total  = ArraySize(tickets);
      int closed = 0;
      for(int k = 0; k < total; k++)
      {
         ResetLastError();
         bool ok      = m_trade.PositionClose(tickets[k]);
         uint ret     = m_trade.ResultRetcode();
         bool success = ok && (ret == TRADE_RETCODE_DONE || ret == TRADE_RETCODE_DONE_PARTIAL);
         if(RegisterTradeResult(success, action))
            closed++;
      }
      return closed;
   }

   /// @brief 按当前品种最小、最大手数和手数步长规范化下单手数。
   /// @param vol 原始计划手数（单位：手）。
   /// @return 向下对齐步长并钳制在品种允许区间内的手数（单位：手，保留两位小数）。
   double NormalizeVolume(double vol) const
   {
      string symbol  = (CheckPointer(m_config) != POINTER_INVALID) ? m_config.Symbol() : _Symbol;
      double minVol  = SymbolInfoDouble(symbol, SYMBOL_VOLUME_MIN);
      double maxVol  = SymbolInfoDouble(symbol, SYMBOL_VOLUME_MAX);
      double stepVol = SymbolInfoDouble(symbol, SYMBOL_VOLUME_STEP);
      if(stepVol > 0.0)
         vol = MathFloor(vol / stepVol) * stepVol;
      vol = MathMax(minVol, MathMin(maxVol, vol));
      return NormalizeDouble(vol, 2);
   }

   /// @brief 计算指定层序的下单手数，并校验是否超出双侧总手数上限。
   /// @param layerIndex 当前层序号（从 0 起算，单位：层）。
   /// @param currentTotalLots 当前双侧已有总持仓手数（单位：手）。
   /// @return 合规下单手数（单位：手）；若加上新层后超过总手数上限则返回 0.0。
   double LotForLayer(const int layerIndex, const double currentTotalLots) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return 0.0;

      double vol = m_config.LotPerLayer() * MathPow(m_config.LotMultiplier(), (double)layerIndex);
      vol = NormalizeVolume(vol);
      if(currentTotalLots + vol > m_config.MaxTotalLots() + 1e-9)
         return 0.0;   // 总手数上限已满，不再开新层
      return vol;
   }

   /// @brief 按市价开立一层指定方向仓位，并校验返回码与登记交易结果。
   /// @param type 开仓方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @param volume 已规范化的下单手数（单位：手）。
   /// @return 交易提交且返回码为 DONE、DONE_PARTIAL 或 PLACED 时返回 true，否则返回 false。
   bool OpenLayer(const ENUM_POSITION_TYPE type, const double volume)
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return false;

      ResetLastError();
      bool ok = false;
      if(type == POSITION_TYPE_BUY)
         ok = m_trade.Buy(volume, m_config.Symbol(), 0.0, 0.0, 0.0, m_config.OrderComment());
      else
         ok = m_trade.Sell(volume, m_config.Symbol(), 0.0, 0.0, 0.0, m_config.OrderComment());

      uint ret = m_trade.ResultRetcode();
      bool success = ok && (ret == TRADE_RETCODE_DONE || ret == TRADE_RETCODE_DONE_PARTIAL || ret == TRADE_RETCODE_PLACED);
      return RegisterTradeResult(success, type == POSITION_TYPE_BUY ? "开多" : "开空");
   }

   /// @brief 平掉当前品种、本 EA 魔术号下某一方向的全部持仓。
   /// @param type 待平仓方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @return 全部目标持仓均平仓成功时返回 true；若存在任一笔平仓失败则返回 false。
   /// @note 先收集稳定 ticket 快照再逐笔执行平仓，避免成交引起持仓集合变化导致索引错位；逐笔记录结果并支持部分成功语义。
   bool CloseSide(const ENUM_POSITION_TYPE type)
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return false;

      string symbol = m_config.Symbol();
      long   magic  = m_config.Magic();
      ulong  tickets[];
      int    count = 0;

      for(int i = PositionsTotal() - 1; i >= 0; i--)
      {
         ulong ticket = PositionGetTicket(i);
         if(ticket == 0)
            continue;
         if(PositionGetString(POSITION_SYMBOL) != symbol)
            continue;
         if(PositionGetInteger(POSITION_MAGIC) != magic)
            continue;
         if((ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE) != type)
            continue;

         ArrayResize(tickets, count + 1);
         tickets[count] = ticket;
         count++;
      }

      return (CloseTickets(tickets, "平仓") == count);
   }
};

#endif
