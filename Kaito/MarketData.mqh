//+------------------------------------------------------------------+
//|                                                   MarketData.mqh |
//|          Kaito EA 行情层：D1 ATR 指标、报价、K 线与交易时段查询  |
//+------------------------------------------------------------------+
#ifndef KAITO_MARKETDATA_MQH
#define KAITO_MARKETDATA_MQH

#property strict

#include "Inputs.mqh"

/// @brief 行情与指标数据读取器，仅负责行情采集与指标句柄生命周期，不参与交易决策。
class CKaitoMarketData
{
private:
   /// @brief 目标交易品种名称。
   string m_symbol;
   /// @brief 目标品种 D1 周期 25 期 ATR 指标句柄（缓冲区 0=主线）。
   int    m_atrHandle;

public:
   /// @brief 构造函数，初始化品种与无效指标句柄。
   CKaitoMarketData() : m_symbol(""), m_atrHandle(INVALID_HANDLE)
   {
   }

   /// @brief 析构函数，确保遗留的 ATR 指标句柄被释放。
   ~CKaitoMarketData()
   {
      Shutdown();
   }

   /// @brief 初始化行情层并创建指定品种的 D1 ATR(25) 指标句柄。
   /// @param symbol 目标交易品种名称。
   /// @return 指标句柄创建成功返回 true；创建失败时释放旧句柄并返回 false。
   /// @note 重复初始化时会先释放旧句柄，避免指标句柄泄漏。
   bool Initialize(const string symbol)
   {
      Shutdown();
      m_symbol = symbol;
      ResetLastError();
      m_atrHandle = iATR(m_symbol, PERIOD_D1, KAITO_ATR_PERIOD);
      if(m_atrHandle == INVALID_HANDLE)
      {
         int err = GetLastError();
         PrintFormat("Kaito: 创建 D1 ATR(%d) 句柄失败 | symbol=%s | err=%d",
                     KAITO_ATR_PERIOD, m_symbol, err);
         return(false);
      }
      return(true);
   }

   /// @brief 释放 ATR 指标句柄并重置为 INVALID_HANDLE。
   void Shutdown()
   {
      if(m_atrHandle != INVALID_HANDLE)
      {
         IndicatorRelease(m_atrHandle);
         m_atrHandle = INVALID_HANDLE;
      }
   }

   /// @brief 获取目标品种当前 M1 周期历史 K 线总数。
   /// @return M1 K 线根数（单位：根）。
   int GetMinuteBarCount() const
   {
      return(iBars(m_symbol, PERIOD_M1));
   }

   /// @brief 获取目标品种当前 D1 周期历史 K 线总数。
   /// @return D1 K 线根数（单位：根）。
   int GetDailyBarCount() const
   {
      return(iBars(m_symbol, PERIOD_D1));
   }

   /// @brief 读取目标品种最新的买一价与卖一价。
   /// @param bid 输出买一价（单位：报价价格）。
   /// @param ask 输出卖一价（单位：报价价格）。
   /// @return 点值有效且买卖报价读取成功时返回 true。
   bool GetBidAsk(double &bid, double &ask) const
   {
      if(_Point == 0.0)
         return(false);
      ask = SymbolInfoDouble(m_symbol, SYMBOL_ASK);
      bid = SymbolInfoDouble(m_symbol, SYMBOL_BID);
      return(true);
   }

   /// @brief 读取目标品种最近一根已收盘 D1 K 线（shift=1）的 ATR(25) 数值。
   /// @param atrValue 输出已收盘 D1 ATR 价格距离（单位：报价价格）。
   /// @return 指标句柄有效、已计算根数充足且数值有效大于 0 时返回 true；否则返回 false 且调用方不得使用输出值。
   /// @note 读取 D1 ATR 缓冲区编号 0，采用时间序列索引（0=当前未收盘日线，1=最近已收盘日线）。
   ///       在 MT5 策略测试器中，跨周期指标由 CopyBuffer 触发惰性计算，因此需先调用 CopyBuffer 再核验 BarsCalculated。
   bool TryGetClosedDailyAtr(double &atrValue) const
   {
      atrValue = 0.0;
      if(m_atrHandle == INVALID_HANDLE)
         return(false);

      double atr[];
      ArraySetAsSeries(atr, true);
      ResetLastError();
      int copied = CopyBuffer(m_atrHandle, 0, 0, 2, atr);
      if(copied < 2 || BarsCalculated(m_atrHandle) < 2)
         return(false);
      if(!MathIsValidNumber(atr[1]) || atr[1] <= 0.0 || atr[1] == EMPTY_VALUE)
         return(false);

      atrValue = atr[1];
      return(true);
   }

   /// @brief 查询指定品种在当前交易服务器时间所处交易时段的剩余可交易秒数。
   /// @param symbol 待查询的交易品种名称。
   /// @return 处于交易时段内时返回距时段结束的剩余秒数（单位：秒）；不在时段内返回 0；若品种未配置任何交易时段则返回 INT_MAX。
   int GetSessionRemainingSeconds(const string symbol) const
   {
      MqlDateTime t;
      TimeToStruct(TimeTradeServer(), t);
      int now = t.hour * 3600 + t.min * 60 + t.sec;
      datetime from = 0;
      datetime to   = 0;
      for(uint i = 0; i < 10; i++)
      {
         if(!SymbolInfoSessionTrade(symbol, (ENUM_DAY_OF_WEEK)t.day_of_week, i, from, to))
         {
            if(i > 0)
               return(0);
            for(int d = 0; d < 7; d++)
            {
               if(SymbolInfoSessionTrade(symbol, (ENUM_DAY_OF_WEEK)d, 0, from, to))
                  return(0);
            }
            return(INT_MAX);
         }
         if(now >= (int)from && now < (int)to)
            return((int)to - now);
      }
      return(0);
   }

   /// @brief 根据指定星期几的交易时段配置计算当日允许的最晚平仓分钟数。
   /// @param weekday 星期枚举值（0=周日 .. 6=周六）。
   /// @param targetMinute 期望平仓目标时间（单位：距当日 00:00 的分钟数）。
   /// @return 被交易时段收盘前 5 分钟钳位后的有效平仓分钟数（单位：分钟）。
   int ClampClosingMinuteToSession(const int weekday, const int targetMinute) const
   {
      int previous   = -1;
      int containing = -1;
      datetime from  = 0;
      datetime to    = 0;
      for(uint i = 0; i < 10; i++)
      {
         if(!SymbolInfoSessionTrade(m_symbol, (ENUM_DAY_OF_WEEK)weekday, i, from, to))
            break;
         if(to <= from)
            continue;
         int end = (int)to / 60;
         if(targetMinute >= end)
            previous = MathMax(previous, end);
         else if(targetMinute >= (int)from / 60)
            containing = end;
      }
      int end = (containing >= 0 ? containing : previous);
      return(end < 0 ? targetMinute : MathMin(targetMinute, end - 5));
   }
};

#endif // KAITO_MARKETDATA_MQH
//+------------------------------------------------------------------+
