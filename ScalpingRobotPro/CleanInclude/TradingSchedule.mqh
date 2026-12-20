//+------------------------------------------------------------------+
//| TradingSchedule.mqh                                              |
//| 模块：交易时段与日历窗口控制                                                 |
//+------------------------------------------------------------------+
/// @file TradingSchedule.mqh
/// @brief 负责解析星期/时段窗口、节假日与非农周五控制，判断当前时刻是否允许交易。
/// @note 内部保留原始 SRP_TRADING_SCHEDULE_MQH 逻辑。
#ifndef SRP_CLEAN_TRADING_SCHEDULE_MQH
#define SRP_CLEAN_TRADING_SCHEDULE_MQH

#ifndef SRP_TRADING_SCHEDULE_MQH
#define SRP_TRADING_SCHEDULE_MQH

// Configure the allowed trading sessions.
struct SrpTradingScheduleSettings
{
   bool trading_during_holidays;
   bool trading_nonfarm_friday;

   bool all_sessions;
   bool trading_24h;
   bool sydney_session;
   bool tokyo_session;
   bool london_session;
   bool new_york_session;

   int sydney_start_hour;
   int sydney_end_hour;
   int tokyo_start_hour;
   int tokyo_end_hour;
   int london_start_hour;
   int london_end_hour;
   int new_york_start_hour;
   int new_york_end_hour;

   bool monday;
   string monday_start;
   string monday_end;
   bool tuesday;
   string tuesday_start;
   string tuesday_end;
   bool wednesday;
   string wednesday_start;
   string wednesday_end;
   bool thursday;
   string thursday_start;
   string thursday_end;
   bool friday;
   string friday_start;
   string friday_end;
};

struct SrpTradingScheduleState
{
   int cached_day_of_year;
   bool calendar_message_sent;
};

void Srp_InitializeTradingScheduleStateManaged(
   const int decoded_day_of_year,
   SrpTradingScheduleState &state,
   long &day_scoped_state)
{

   state.calendar_message_sent=false;
   day_scoped_state=(long)((ulong)day_scoped_state&~(ulong)255);
   state.cached_day_of_year=decoded_day_of_year;
}

void Srp_InitializeSessionHourBounds(SrpTradingScheduleSettings &settings)
{
   settings.sydney_start_hour=23;
   settings.sydney_end_hour=8;
   settings.tokyo_start_hour=2;
   settings.tokyo_end_hour=11;
   settings.london_start_hour=9;
   settings.london_end_hour=16;
   settings.new_york_start_hour=14;
   settings.new_york_end_hour=22;
}

bool Srp_ScheduleHourWindowMatches(const int hour,
                                   const int start_hour,
                                   const int end_hour)
{
   if(start_hour<end_hour)
      return (hour>=start_hour && hour<end_hour);

   return (hour>=start_hour || hour<end_hour);
}

bool Srp_FirstCalendarWindowAllows(const datetime now,
                                   const datetime first,
                                   const datetime second)
{
   if(first<second)
      return (now>=first && now<=second);

   if(first==second)
      return false;

   return (now>=first || now<=second);
}

bool Srp_SecondCalendarWindowBlocks(const datetime now,
                                    const datetime first,
                                    const datetime second)
{
   if(first<second)
      return (now>=first && now<=second);

   if(first>second)
      return (now>=first || now<=second);

   return false;
}

bool Srp_WeekdayWindowMatches(const datetime now,
                              const datetime start_time,
                              const datetime end_time)
{
   if(start_time<end_time)
      return (now>=start_time && now<=end_time);

   if(start_time>end_time)
      return (now>=start_time || now<=end_time);

   return false;
}

bool Srp_TradingScheduleAllows(const SrpTradingScheduleSettings &settings,
                              SrpTradingScheduleState &state,
                              long &day_scoped_state)
{

   MqlDateTime first_sample;
   const datetime first_now=TimeCurrent();
   TimeToStruct(first_now,first_sample);
   if(first_sample.day_of_year!=state.cached_day_of_year)
   {
      state.cached_day_of_year=first_sample.day_of_year;

      day_scoped_state=(long)((ulong)day_scoped_state&~(ulong)255);
      state.calendar_message_sent=false;
   }

   MqlDateTime current;
   const datetime second_now=TimeCurrent();
   TimeToStruct(second_now,current);
   datetime comparison_now=second_now;

   if(!settings.trading_during_holidays)
   {

      if((current.mon==1 && current.day<=12)
         || (current.mon==12 && current.day>=12))
      {
         if(!state.calendar_message_sent)
         {

            Print("Trading is blocked during holdiays");
            state.calendar_message_sent=true;
         }
         return false;
      }
   }

   if(!settings.trading_nonfarm_friday
      && current.day_of_week==5
      && current.day<=7)
   {
      if(!state.calendar_message_sent)
      {
         Print("Trading is blocked on NonFarm Friday");
         state.calendar_message_sent=true;
      }
      return false;
   }

   comparison_now=StringToTime(TimeToString(second_now,4));

   const datetime first_calendar_start=StringToTime("00:59");
   const datetime first_calendar_end=StringToTime("22:50");
   if(!Srp_FirstCalendarWindowAllows(comparison_now,
                                     first_calendar_start,
                                     first_calendar_end))
      return false;

   const datetime second_calendar_start=StringToTime("17:30");
   const datetime second_calendar_end=StringToTime("18:00");
   if(Srp_SecondCalendarWindowBlocks(comparison_now,
                                     second_calendar_start,
                                     second_calendar_end))
      return false;

   bool session_matched=settings.all_sessions;
   if(!settings.all_sessions)
   {
      if(settings.sydney_session
         && Srp_ScheduleHourWindowMatches(current.hour,
                                          settings.sydney_start_hour,
                                          settings.sydney_end_hour))
         session_matched=true;
      else if(settings.tokyo_session
              && Srp_ScheduleHourWindowMatches(current.hour,
                                               settings.tokyo_start_hour,
                                               settings.tokyo_end_hour))
         session_matched=true;
      else if(settings.london_session
              && Srp_ScheduleHourWindowMatches(current.hour,
                                               settings.london_start_hour,
                                               settings.london_end_hour))
         session_matched=true;
      else if(settings.new_york_session
              && Srp_ScheduleHourWindowMatches(current.hour,
                                               settings.new_york_start_hour,
                                               settings.new_york_end_hour))
         session_matched=true;
   }

   if(!session_matched)
      return false;

   if(settings.trading_24h)
      return true;

   string weekday_start="";
   string weekday_end="";

   switch(current.day_of_week)
   {
      case 1:
         if(!settings.monday) return false;
         weekday_start=settings.monday_start;
         weekday_end=settings.monday_end;
         break;
      case 2:
         if(!settings.tuesday) return false;
         weekday_start=settings.tuesday_start;
         weekday_end=settings.tuesday_end;
         break;
      case 3:
         if(!settings.wednesday) return false;
         weekday_start=settings.wednesday_start;
         weekday_end=settings.wednesday_end;
         break;
      case 4:
         if(!settings.thursday) return false;
         weekday_start=settings.thursday_start;
         weekday_end=settings.thursday_end;
         break;
      case 5:
         if(!settings.friday) return false;
         weekday_start=settings.friday_start;
         weekday_end=settings.friday_end;
         break;
      default:
         return false;
   }

   if(weekday_start=="" || weekday_end=="")
      return false;

   const datetime weekday_start_time=StringToTime(weekday_start);
   const datetime weekday_end_time=StringToTime(weekday_end);
   return Srp_WeekdayWindowMatches(comparison_now,
                                   weekday_start_time,
                                   weekday_end_time);
}

#endif

#endif // SRP_CLEAN_TRADING_SCHEDULE_MQH
