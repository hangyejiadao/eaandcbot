//+------------------------------------------------------------------+
//|                                                   MarketData.mqh |
//|          Kaito EA 行情层：D1 ATR 指标、报价、K 线与交易时段查询  |
//+------------------------------------------------------------------+
#ifndef KAITO_MARKETDATA_MQH
#define KAITO_MARKETDATA_MQH

#property strict

#include "Inputs.mqh"
#include "State.mqh"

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

   /// @brief 判断给定 UTC 时间是否处于美东夏令时区间（3 月第 2 个周日 07:00 UTC 至 11 月第 1 个周日 06:00 UTC）。
   /// @param utcTime 待判断的 UTC 时间戳（单位：秒）。
   /// @return 处于美东夏令时返回 true，冬令时返回 false。
   bool IsUsDstUtc(const datetime utcTime) const
   {
      MqlDateTime s;
      TimeToStruct(utcTime, s);
      if(s.mon > 3 && s.mon < 11)
         return(true);
      if(s.mon < 3 || s.mon > 11)
         return(false);

      MqlDateTime monthStart;
      monthStart.year = s.year;
      monthStart.mon  = s.mon;
      monthStart.day  = 1;
      monthStart.hour = 0;
      monthStart.min  = 0;
      monthStart.sec  = 0;
      TimeToStruct(StructToTime(monthStart), monthStart);
      int firstSunday = (monthStart.day_of_week == 0 ? 1 : (8 - monthStart.day_of_week));

      if(s.mon == 3)
      {
         int secondSunday = firstSunday + 7;
         return(s.day > secondSunday || (s.day == secondSunday && s.hour >= 7));
      }
      return(s.day < firstSunday || (s.day == firstSunday && s.hour < 6));
   }

   /// @brief 获取 Kaito 策略基准时钟（纽约收盘对齐的 GMT+2/+3）相对 UTC 的偏移小时数。
   /// @param utcTime 参考 UTC 时间戳（单位：秒）。
   /// @return 美东夏令时返回 3，美东冬令时返回 2（单位：小时）。
   int GetReferenceGmtOffset(const datetime utcTime) const
   {
      return(IsUsDstUtc(utcTime) ? 3 : 2);
   }

   /// @brief 在策略测试器自动模式下依据品种周日与周五交易时段推断经纪商的冬/夏令时 GMT 偏移。
   /// @param winterOffset 输出推断的经纪商冬令时 GMT 偏移（单位：小时）。
   /// @param summerOffset 输出推断的经纪商夏令时 GMT 偏移（单位：小时）。
   /// @return 成功根据交易时段识别常见 GMT+0（如 Exness）或 GMT+2/+3 经纪商时返回 true；未识别时回退为手动参数并返回 false。
   bool DetectTesterBrokerOffsets(int &winterOffset, int &summerOffset) const
   {
      winterOffset = InpWinterGmtOffset;
      summerOffset = InpSummerGmtOffset;

      datetime sunFrom = 0, sunTo = 0;
      bool hasSundaySession = SymbolInfoSessionTrade(m_symbol, SUNDAY, 0, sunFrom, sunTo) && (sunTo > sunFrom);

      datetime friFrom = 0, friTo = 0;
      bool hasFridaySession = false;
      int friEndMin = -1;
      for(uint i = 0; i < 10; i++)
      {
         if(!SymbolInfoSessionTrade(m_symbol, FRIDAY, i, friFrom, friTo))
            break;
         if(friTo > friFrom)
         {
            hasFridaySession = true;
            friEndMin = MathMax(friEndMin, (int)friTo / 60);
         }
      }

      if(hasSundaySession)
      {
         int sunStartMin = (int)sunFrom / 60;
         //--- 周日晚间 20:30~22:30 开盘且周五 20:30~22:30 收盘为典型固定 GMT+0 经纪商（例如 Exness）
         if(sunStartMin >= 1230 && sunStartMin <= 1350 && (!hasFridaySession || (friEndMin >= 1230 && friEndMin <= 1350)))
         {
            winterOffset = 0;
            summerOffset = 0;
            return(true);
         }
         //--- 周日 22:31~23:45 开盘为典型 GMT+1/+2 固定偏移经纪商
         if(sunStartMin > 1350 && sunStartMin <= 1425)
         {
            winterOffset = 1;
            summerOffset = 1;
            return(true);
         }
         return(false);
      }

      //--- 无周日交易时段且周五收盘不早于 22:50，属于标准纽约收盘 GMT+2/+3 经纪商（如 IC Markets / Upcomers）
      if(hasFridaySession && friEndMin >= 1370)
      {
         winterOffset = 2;
         summerOffset = 3;
         return(true);
      }
      return(false);
   }

   /// @brief 计算给定服务器时间对应的经纪商 GMT 偏移小时数。
   /// @param serverTime 经纪商服务器时间戳（单位：秒）。
   /// @param state 运行状态对象，提供测试器/手动模式解析后的冬夏令时偏移。
   /// @return 当前时刻经纪商服务器相对 UTC 的小时偏移（单位：小时，范围 -12~+14）。
   /// @note 实盘/模拟盘自动模式直接通过 TimeTradeServer() - TimeGMT() 实时测算；回测或手动模式按美东夏令时在冬/夏偏移间切换。
   int GetBrokerGmtOffset(const datetime serverTime, const SKaitoRuntimeState &state) const
   {
      if(InpBrokerTzMode == BrokerTzAuto && !MQLInfoInteger(MQL_TESTER))
      {
         datetime gmtNow    = TimeGMT();
         datetime srvNow    = TimeTradeServer();
         if(srvNow <= 0)
            srvNow = serverTime;
         if(gmtNow > 0 && srvNow > 0)
         {
            int liveOffset = (int)MathRound((double)(srvNow - gmtNow) / 3600.0);
            if(liveOffset >= -12 && liveOffset <= 14)
               return(liveOffset);
         }
      }

      //--- 使用冬令时偏移估算 UTC 并判断是否处于美东夏令时（切换发生在周日休市时段，无交易期歧义）
      datetime approxUtc = serverTime - state.brokerWinterOffset * 3600;
      return(IsUsDstUtc(approxUtc) ? state.brokerSummerOffset : state.brokerWinterOffset);
   }

   /// @brief 计算将经纪商服务器时间换算到策略基准时钟（GMT+2/+3）所需的秒数偏移量。
   /// @param serverTime 经纪商服务器时间戳（单位：秒）。
   /// @param state 运行状态对象。
   /// @return 策略基准时间减去经纪商服务器时间的差值（单位：秒）；标准 GMT+2/+3 经纪商返回 0。
   int GetStrategyShiftSeconds(const datetime serverTime, const SKaitoRuntimeState &state) const
   {
      int brokerOffset = GetBrokerGmtOffset(serverTime, state);
      datetime utcTime = serverTime - brokerOffset * 3600;
      int refOffset    = GetReferenceGmtOffset(utcTime);
      return((refOffset - brokerOffset) * 3600);
   }

   /// @brief 将经纪商服务器时间戳换算为 Kaito 策略基准时钟（GMT+2/+3）时间戳。
   /// @param serverTime 经纪商服务器时间戳（单位：秒）。
   /// @param state 运行状态对象。
   /// @return 换算后的策略基准时间戳（单位：秒）。
   datetime ToStrategyTime(const datetime serverTime, const SKaitoRuntimeState &state) const
   {
      return(serverTime + GetStrategyShiftSeconds(serverTime, state));
   }

   /// @brief 将策略基准平仓目标时间换算到经纪商服务器交易时段，并按时段收盘前 5 分钟进行安全钳位。
   /// @param strategyMidnight 当日策略基准零点时间戳（单位：秒）。
   /// @param targetStrategyMinute 策略基准期望平仓时间（单位：距策略零点的分钟数）。
   /// @param shiftSeconds 策略基准时间相对服务器时间的秒数差值（单位：秒）。
   /// @return 钳位后的策略基准有效平仓分钟数（单位：距策略零点的分钟数）。
   /// @note 当 shiftSeconds=0（GMT+2/+3 经纪商）时与原版按日内交易时段钳位逻辑完全等价；
   ///       在 GMT+0 等非标时区经纪商上可确保始终在服务器真实收盘前 5 分钟平仓。
   int ClampClosingMinuteToSession(const datetime strategyMidnight,
                                   const int targetStrategyMinute,
                                   const int shiftSeconds) const
   {
      datetime targetServerTime = strategyMidnight + targetStrategyMinute * 60 - shiftSeconds;
      MqlDateTime srvDt;
      TimeToStruct(targetServerTime, srvDt);
      int targetServerMin = srvDt.hour * 60 + srvDt.min;

      int previous   = -1;
      int containing = -1;
      datetime from  = 0;
      datetime to    = 0;
      for(uint i = 0; i < 10; i++)
      {
         if(!SymbolInfoSessionTrade(m_symbol, (ENUM_DAY_OF_WEEK)srvDt.day_of_week, i, from, to))
            break;
         if(to <= from)
            continue;
         int end = (int)to / 60;
         if(targetServerMin >= end)
            previous = MathMax(previous, end);
         else if(targetServerMin >= (int)from / 60)
            containing = end;
      }

      int end = (containing >= 0 ? containing : previous);
      if(end < 0)
         return(targetStrategyMinute);

      int clampedServerMin   = MathMin(targetServerMin, end - 5);
      datetime serverMid     = (datetime)((long)targetServerTime / 86400 * 86400);
      datetime clampedStrDt  = serverMid + clampedServerMin * 60 + shiftSeconds;
      return((int)((clampedStrDt - strategyMidnight) / 60));
   }
};

#endif // KAITO_MARKETDATA_MQH
//+------------------------------------------------------------------+
