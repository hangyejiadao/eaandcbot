// 状态层：集中声明策略数据结构与运行期状态封装类。
#ifndef GIA_STATE_MQH
#define GIA_STATE_MQH

#include "Inputs.mqh"

/// @brief 亚盘箱体统计结果快照，全部价格字段单位均为报价价格，振幅为价格差。
struct SGiaAsiaRange
{
   bool     valid;            // 当日亚盘区间是否有效且满足 K 线数量与振幅比例门槛
   int      date_key;         // 日期编码（格式 YYYYMMDD，基于交易服务器时间）
   double   high_price;       // 亚盘最高价（单位：报价价格）
   double   low_price;        // 亚盘最低价（单位：报价价格）
   double   range_price;      // 亚盘振幅（high_price - low_price，单位：报价价格差）
   double   open_price;       // 亚盘首根 K 线开盘价（单位：报价价格）
   double   close_price;      // 亚盘末根已收盘 K 线收盘价（单位：报价价格）
   int      bar_count;        // 实际统计到的亚盘已收盘 K 线根数（单位：根）

   /// @brief 重置亚盘区间快照为初始无效状态。
   void Reset()
   {
      valid       = false;
      date_key    = 0;
      high_price  = 0.0;
      low_price   = 0.0;
      range_price = 0.0;
      open_price  = 0.0;
      close_price = 0.0;
      bar_count   = 0;
   }
};

/// @brief 黄金日内多因子策略运行期状态管理类，集中维护新柱时间戳、亚盘快照缓存及日内去重状态。
class CGiaState
{
private:
   /// @brief 已处理的最近工作周期 K 线开盘时间（单位：秒，用于新柱去重），由应用层写入。
   datetime      m_lastWorkBarTime;

   /// @brief 当日亚盘区间快照缓存，由应用层协调行情层重建并写入。
   SGiaAsiaRange m_asiaRange;

   /// @brief 当日是否已执行过亚盘突破入场的日期编码（YYYYMMDD，0 表示未入场），由应用层写入。
   int           m_asiaTradedDateKey;

   /// @brief 可选时段微结构模块最近一次触发的小时键（YYYYMMDDHH），由应用层写入以防同小时重复开仓。
   long          m_lastTodHourKey;

   /// @brief 当日执行日内强平的日期编码（YYYYMMDD），由应用层写入。
   int           m_lastFlatDateKey;

public:
   /// @brief 构造运行状态对象并初始化全部字段为默认值。
   CGiaState()
   {
      Reset();
   }

   /// @brief 重置全部运行期状态与当日亚盘快照缓存。
   void Reset()
   {
      m_lastWorkBarTime   = 0;
      m_asiaRange.Reset();
      m_asiaTradedDateKey = 0;
      m_lastTodHourKey    = 0;
      m_lastFlatDateKey   = 0;
   }

   /// @brief 仅重置当日亚盘区间快照缓存。
   void ResetAsiaRange()
   {
      m_asiaRange.Reset();
   }

   /// @brief 获取最近已处理的工作周期 K 线开盘时间。
   /// @return K 线开盘时间戳（单位：秒）。
   datetime LastWorkBarTime() const { return(m_lastWorkBarTime); }

   /// @brief 更新最近已处理的工作周期 K 线开盘时间。
   /// @param bar_time 工作周期 K 线开盘时间戳（单位：秒）。
   void SetLastWorkBarTime(const datetime bar_time) { m_lastWorkBarTime = bar_time; }

   /// @brief 判断当前缓存的亚盘区间快照是否已针对指定日期建立且有效。
   /// @param date_key 目标日期编码（YYYYMMDD）。
   /// @return 快照有效且日期编码匹配时返回 true，否则返回 false。
   bool IsAsiaRangeReady(const int date_key) const
   {
      return(m_asiaRange.valid && m_asiaRange.date_key == date_key);
   }

   /// @brief 读取当前缓存的亚盘区间快照副本。
   /// @param out_range 输出接收快照内容的结构体引用。
   void GetAsiaRange(SGiaAsiaRange &out_range) const
   {
      out_range = m_asiaRange;
   }

   /// @brief 更新缓存的亚盘区间快照。
   /// @param range 已重建的亚盘区间快照结构体。
   void SetAsiaRange(const SGiaAsiaRange &range)
   {
      m_asiaRange = range;
   }

   /// @brief 获取当日已执行亚盘突破入场的日期编码。
   /// @return 日期编码（YYYYMMDD，0 表示未记录入场）。
   int AsiaTradedDateKey() const { return(m_asiaTradedDateKey); }

   /// @brief 记录已执行亚盘突破入场的日期编码。
   /// @param date_key 日期编码（YYYYMMDD）。
   void SetAsiaTradedDateKey(const int date_key) { m_asiaTradedDateKey = date_key; }

   /// @brief 获取时段微结构模块最近一次处理的小时键。
   /// @return 小时键（格式 YYYYMMDDHH）。
   long LastTodHourKey() const { return(m_lastTodHourKey); }

   /// @brief 记录时段微结构模块已处理的小时键。
   /// @param hour_key 小时键（格式 YYYYMMDDHH）。
   void SetLastTodHourKey(const long hour_key) { m_lastTodHourKey = hour_key; }

   /// @brief 获取当日已执行日内强平的日期编码。
   /// @return 日期编码（YYYYMMDD）。
   int LastFlatDateKey() const { return(m_lastFlatDateKey); }

   /// @brief 记录当日已执行日内强平的日期编码。
   /// @param date_key 日期编码（YYYYMMDD）。
   void SetLastFlatDateKey(const int date_key) { m_lastFlatDateKey = date_key; }
};

#endif
