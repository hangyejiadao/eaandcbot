// 行情层：读取历史 K 线、校验数据完整性并重建亚盘箱体区间，不执行任何交易。
#ifndef GIA_MARKETDATA_MQH
#define GIA_MARKETDATA_MQH

#include "State.mqh"

/// @brief 黄金日内多因子策略行情数据类，封装时间编码工具、历史 K 线读取与亚盘箱体统计逻辑。
class CGiaMarketData
{
private:
   /// @brief 只读策略配置对象指针，由 Configure 方法注入。
   const CGiaConfig *m_config;

public:
   /// @brief 构造行情数据对象并将配置指针初始化为空。
   CGiaMarketData()
      : m_config(NULL)
   {
   }

   /// @brief 绑定策略配置对象。
   /// @param config 已初始化的只读策略配置对象引用。
   void Configure(const CGiaConfig &config)
   {
      m_config = GetPointer(config);
   }

   /// @brief 将服务器时间转换为 YYYYMMDD 整数日期编码。
   /// @param t 待转换的服务器时间（单位：秒）。
   /// @return 日期编码整数，例如 20261209。
   static int MakeDateKey(const datetime t)
   {
      MqlDateTime st;
      TimeToStruct(t, st);
      return(st.year * 10000 + st.mon * 100 + st.day);
   }

   /// @brief 将服务器时间转换为当日零点（00:00:00）的时间戳。
   /// @param t 待转换的服务器时间（单位：秒）。
   /// @return 当日 00:00:00 的时间戳（单位：秒）。
   static datetime DayStart(const datetime t)
   {
      MqlDateTime st;
      TimeToStruct(t, st);
      st.hour = 0;
      st.min  = 0;
      st.sec  = 0;
      return(StructToTime(st));
   }

   /// @brief 校验单根 K 线四价是否均为有限正数且高低关系合法。
   /// @param bar 待校验的 K 线结构。
   /// @return OHLC 全部有效且大于零，且最高价不低于最低价时返回 true。
   static bool IsValidBar(const MqlRates &bar)
   {
      if(!MathIsValidNumber(bar.open) || !MathIsValidNumber(bar.high) ||
         !MathIsValidNumber(bar.low)  || !MathIsValidNumber(bar.close))
         return(false);
      if(bar.open <= 0.0 || bar.high <= 0.0 || bar.low <= 0.0 || bar.close <= 0.0)
         return(false);
      if(bar.high < bar.low)
         return(false);
      return(true);
   }

   /// @brief 读取当前工作周期最新柱（shift=0）的开盘时间，用于新 K 线出现检测。
   /// @param bar_time 输出工作周期当前未收盘柱开盘时间戳（单位：秒）。
   /// @return 配置有效且成功复制到 1 根 K 线时返回 true，否则返回 false。
   /// @note 仅用于新 K 线时间变化检测，不用于交易信号计算。
   bool ReadLatestWorkBarTime(datetime &bar_time) const
   {
      bar_time = 0;
      if(CheckPointer(m_config) == POINTER_INVALID)
         return(false);

      MqlRates head[];
      ArraySetAsSeries(head, true);
      ResetLastError();
      if(CopyRates(m_config.Symbol(), m_config.WorkTimeframe(), 0, 1, head) != 1)
         return(false);

      bar_time = head[0].time;
      return(true);
   }

   /// @brief 复制最近 N 根时间序列 K 线（索引 0 为当前未收盘柱，1 为最近已收盘柱）。
   /// @param timeframe 目标周期。
   /// @param count 请求复制的 K 线根数（单位：根）。
   /// @param rates 输出动态数组（方法内部会设置为时间序列顺序）。
   /// @return 复制数量满足要求且最近两根柱均有效时返回 true，否则返回 false。
   bool CopyRatesSeries(const ENUM_TIMEFRAMES timeframe, const int count, MqlRates &rates[]) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID || count < 2)
         return(false);

      string symbol = m_config.Symbol();
      ArraySetAsSeries(rates, true);
      ResetLastError();
      int copied = CopyRates(symbol, timeframe, 0, count, rates);
      if(copied < count)
      {
         int err = GetLastError();
         if(m_config.EnableVerboseLog())
            PrintFormat("读取 K 线不足：symbol=%s tf=%s req=%d got=%d err=%d",
                        symbol, EnumToString(timeframe), count, copied, err);
         return(false);
      }
      if(!IsValidBar(rates[0]) || !IsValidBar(rates[1]))
         return(false);
      return(true);
   }

   /// @brief 基于已收盘 K 线（shift>=1）重建指定日期的亚盘箱体高低点与动量信息。
   /// @param rates 已按时间序列排列的 K 线数组（索引 1 起为已收盘 K 线）。
   /// @param target_date_key 目标日期编码（YYYYMMDD）。
   /// @param asia 输出重建后的亚盘区间快照。
   /// @return 亚盘已结束、数据有效且满足最少 K 线数与振幅比例护栏时返回 true。
   bool BuildAsiaRange(const MqlRates &rates[], const int target_date_key, SGiaAsiaRange &asia) const
   {
      asia.Reset();
      asia.date_key = target_date_key;
      if(CheckPointer(m_config) == POINTER_INVALID)
         return(false);

      int total = ArraySize(rates);
      if(total < 20)
         return(false);

      int start_hour = m_config.AsiaStartHour();
      int end_hour   = m_config.AsiaEndHour();

      double   hi         = -1.0;
      double   lo         = -1.0;
      double   first_open = 0.0;
      double   last_close = 0.0;
      datetime first_time = 0;
      datetime last_time  = 0;
      int      cnt        = 0;

      // 仅使用已收盘 K 线（i >= 1），避免纳入当前未收盘柱。
      for(int i = 1; i < total; i++)
      {
         if(!IsValidBar(rates[i]))
            continue;
         MqlDateTime st;
         TimeToStruct(rates[i].time, st);
         int dkey = st.year * 10000 + st.mon * 100 + st.day;
         if(dkey != target_date_key)
            continue;
         if(st.hour < start_hour || st.hour >= end_hour)
            continue;

         if(cnt == 0 || rates[i].high > hi)
            hi = rates[i].high;
         if(cnt == 0 || rates[i].low < lo)
            lo = rates[i].low;

         if(first_time == 0 || rates[i].time < first_time)
         {
            first_time = rates[i].time;
            first_open = rates[i].open;
         }
         if(last_time == 0 || rates[i].time > last_time)
         {
            last_time  = rates[i].time;
            last_close = rates[i].close;
         }
         cnt++;
      }

      asia.bar_count   = cnt;
      asia.high_price  = hi;
      asia.low_price   = lo;
      asia.open_price  = first_open;
      asia.close_price = last_close;

      if(cnt < m_config.MinAsiaBars() || hi <= lo || last_close <= 0.0)
         return(false);

      double range_price = hi - lo;
      double range_ratio = range_price / last_close;
      if(!MathIsValidNumber(range_ratio))
         return(false);
      if(range_ratio < m_config.MinRangeRatio() || range_ratio > m_config.MaxRangeRatio())
         return(false);

      asia.range_price = range_price;
      asia.valid       = true;
      return(true);
   }
};

#endif
