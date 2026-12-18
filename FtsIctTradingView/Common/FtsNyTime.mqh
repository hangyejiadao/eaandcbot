//+------------------------------------------------------------------+
//|                                                    FtsNyTime.mqh |
//|     纽约时间 (America/New_York) 转换、夏令时与 Killzone 工具     |
//+------------------------------------------------------------------+
#ifndef FTS_ICT_COMMON_NYTIME_MQH
#define FTS_ICT_COMMON_NYTIME_MQH

#property strict

/// @brief 经纪商服务器时间到 UTC 的映射模式枚举。
enum ENUM_FTS_TZ_MODE
{
   FTS_TZ_AUTO_SERVER      = 0, // 自动检测 (实时按 TimeCurrent-TimeGMT，回测使用兜底偏移)
   FTS_TZ_FIXED_UTC_OFFSET = 1, // 固定 UTC 小时偏移 (例如 Exness 填 0，固定 UTC+2 填 2)
   FTS_TZ_EET_US_DST       = 2  // EET/EEST 美东联动时区 (冬令时 UTC+2，美东夏令时 UTC+3)
};

/// @brief 纽约时间上下文管理类：将服务器时间确定性转换为纽约本地时间，并判定 Killzone 会话窗口。
class CFtsNyTime
{
private:
   ENUM_FTS_TZ_MODE m_mode;
   double           m_fallbackOffsetHours;
   bool             m_fallbackFollowsUsDst;

   /// @brief 计算某月 1 日是星期几（0=周日 .. 6=周六），通过任意该月日期推导。
   static int FirstDayOfMonthDow(const MqlDateTime &st)
   {
      int dow = st.day_of_week;
      int offset = (st.day - 1) % 7;
      return((dow - offset + 7) % 7);
   }

public:
   CFtsNyTime()
   {
      m_mode = FTS_TZ_AUTO_SERVER;
      m_fallbackOffsetHours = 0.0;
      m_fallbackFollowsUsDst = false;
   }

   /// @brief 配置服务器时区映射模式与回测/离线兜底参数。
   void Configure(const ENUM_FTS_TZ_MODE mode,
                  const double fallbackOffsetHours,
                  const bool fallbackFollowsUsDst)
   {
      m_mode = mode;
      m_fallbackOffsetHours = fallbackOffsetHours;
      m_fallbackFollowsUsDst = fallbackFollowsUsDst;
   }

   /// @brief 判断给定 UTC 时间是否处于美国东部夏令时 (EDT, UTC-4；否则 EST, UTC-5)。
   /// @details 自 2007 年起美东夏令时规则：3 月第 2 个周日 02:00 EST (07:00 UTC) 开始，
   ///          11 月第 1 个周日 02:00 EDT (06:00 UTC) 结束。
   static bool IsUsDstUtc(const datetime utcTime)
   {
      MqlDateTime st;
      TimeToStruct(utcTime, st);

      if(st.mon < 3 || st.mon > 11)
         return(false);
      if(st.mon > 3 && st.mon < 11)
         return(true);

      int dow1 = FirstDayOfMonthDow(st);
      int firstSun = (7 - dow1) % 7 + 1;

      if(st.mon == 3)
      {
         int secondSun = firstSun + 7;
         if(st.day > secondSun)
            return(true);
         if(st.day < secondSun)
            return(false);
         return(st.hour >= 7);
      }

      // 11 月第 1 个周日 06:00 UTC 结束夏令时
      if(st.day < firstSun)
         return(true);
      if(st.day > firstSun)
         return(false);
      return(st.hour < 6);
   }

   /// @brief 将经纪商服务器时间转换为 UTC 时间。
   datetime ServerToUtc(const datetime serverTime) const
   {
      if(serverTime <= 0)
         return(0);

      if(m_mode == FTS_TZ_FIXED_UTC_OFFSET)
      {
         long offsetSec = (long)MathRound(m_fallbackOffsetHours * 3600.0);
         return((datetime)((long)serverTime - offsetSec));
      }

      if(m_mode == FTS_TZ_EET_US_DST)
      {
         // 假设服务器为 UTC+2 或 UTC+3：先按 UTC+2 试算 UTC，若已入美东夏令时则按 UTC+3 折算
         datetime estGuessUtc = (datetime)((long)serverTime - 2 * 3600);
         if(IsUsDstUtc(estGuessUtc))
            return((datetime)((long)serverTime - 3 * 3600));
         return(estGuessUtc);
      }

      // FTS_TZ_AUTO_SERVER: 实时终端且 TimeGMT 与 TimeCurrent 存在显著差异时优先使用实测偏移
      if(!MQLInfoInteger(MQL_TESTER))
      {
         datetime srvNow = TimeCurrent();
         datetime gmtNow = TimeGMT();
         if(srvNow > 0 && gmtNow > 0)
         {
            long diff = (long)srvNow - (long)gmtNow;
            if(MathAbs(diff) <= 14 * 3600 && MathAbs(diff) >= 300)
            {
               long roundedDiff = (long)MathRound((double)diff / 900.0) * 900;
               return((datetime)((long)serverTime - roundedDiff));
            }
         }
      }

      // 回测或 UTC+0 环境下的兜底规则
      if(m_fallbackFollowsUsDst)
      {
         long baseSec = (long)MathRound(m_fallbackOffsetHours * 3600.0);
         datetime guessUtc = (datetime)((long)serverTime - baseSec);
         if(IsUsDstUtc(guessUtc))
            return((datetime)((long)serverTime - (baseSec + 3600)));
         return(guessUtc);
      }

      long fallbackSec = (long)MathRound(m_fallbackOffsetHours * 3600.0);
      return((datetime)((long)serverTime - fallbackSec));
   }

   /// @brief 将经纪商服务器时间转换为纽约本地时间 (EST/EDT)。
   datetime ServerToNy(const datetime serverTime) const
   {
      datetime utc = ServerToUtc(serverTime);
      long nyOffset = IsUsDstUtc(utc) ? (-4 * 3600) : (-5 * 3600);
      return((datetime)((long)utc + nyOffset));
   }

   /// @brief 获取纽约时间结构体以及 YYYYMMDD 日期键与当日分钟数 (0..1439)。
   void GetNyInfo(const datetime serverTime,
                  MqlDateTime &nyStruct,
                  int &nyDateKey,
                  int &nyMinutes) const
   {
      datetime nyTime = ServerToNy(serverTime);
      TimeToStruct(nyTime, nyStruct);
      nyDateKey = nyStruct.year * 10000 + nyStruct.mon * 100 + nyStruct.day;
      nyMinutes = nyStruct.hour * 60 + nyStruct.min;
   }

   /// @brief 将纽约时间格式化为简洁字符串 "MM-DD HH:MM"。
   string FormatNyShort(const datetime serverTime) const
   {
      datetime ny = ServerToNy(serverTime);
      MqlDateTime st;
      TimeToStruct(ny, st);
      return(StringFormat("%02d-%02d %02d:%02d", st.mon, st.day, st.hour, st.min));
   }

   /// @brief 解析 "HHMM-HHMM" 格式的会话字符串为起止分钟数。
   static bool ParseSessionRange(const string sessionStr, int &startMin, int &endMin)
   {
      string cleaned = sessionStr;
      StringTrimLeft(cleaned);
      StringTrimRight(cleaned);
      int dash = StringFind(cleaned, "-");
      if(dash <= 0)
         return(false);

      string sPart = StringSubstr(cleaned, 0, dash);
      string ePart = StringSubstr(cleaned, dash + 1);
      StringTrimLeft(sPart);
      StringTrimRight(sPart);
      StringTrimLeft(ePart);
      StringTrimRight(ePart);

      if(StringLen(sPart) != 4 || StringLen(ePart) != 4)
         return(false);

      int sH = (int)StringToInteger(StringSubstr(sPart, 0, 2));
      int sM = (int)StringToInteger(StringSubstr(sPart, 2, 2));
      int eH = (int)StringToInteger(StringSubstr(ePart, 0, 2));
      int eM = (int)StringToInteger(StringSubstr(ePart, 2, 2));
      if(sH < 0 || sH > 23 || eH < 0 || eH > 24 || sM < 0 || sM > 59 || eM < 0 || eM > 59)
         return(false);
      if(eH == 24 && eM != 0)
         return(false);

      startMin = sH * 60 + sM;
      endMin   = eH * 60 + eM;
      return(true);
   }

   /// @brief 判断给定纽约当日分钟数是否落入会话区间内（支持跨午夜例如 2000-0000 或 2000-0200）。
   static bool IsInSessionMinutes(const int nyMinutes, const int startMin, const int endMin)
   {
      if(startMin == endMin)
         return(false);
      if(startMin < endMin)
         return(nyMinutes >= startMin && nyMinutes < endMin);
      return(nyMinutes >= startMin || nyMinutes < endMin);
   }
};

#endif // FTS_ICT_COMMON_NYTIME_MQH
//+------------------------------------------------------------------+
