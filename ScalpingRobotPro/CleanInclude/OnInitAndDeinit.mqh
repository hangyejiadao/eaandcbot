//+------------------------------------------------------------------+
//| OnInitAndDeinit.mqh                                              |
//| 模块：初始化编排、面板创建与资源释放                                             |
//+------------------------------------------------------------------+
/// @file OnInitAndDeinit.mqh
/// @brief 负责 OnInit 过滤编排、对象与面板创建以及 OnDeinit 清理。
/// @note 无损提取自 SRP_ONINIT_FILTER_ORCHESTRATION_MQH 与 SRP_ONINIT_COMPOSITION_MQH。
#ifndef SRP_CLEAN_ONINIT_DEINIT_MQH
#define SRP_CLEAN_ONINIT_DEINIT_MQH

#ifndef SRP_ONINIT_FILTER_ORCHESTRATION_MQH
#define SRP_ONINIT_FILTER_ORCHESTRATION_MQH

#ifndef SRP_ONINIT_BOOTSTRAP_MQH
#define SRP_ONINIT_BOOTSTRAP_MQH

#include <Trade/Trade.mqh>
#include <Trade/PositionInfo.mqh>

struct SrpOnInitBootstrapState
{

   CTrade *trade_9bb78;
   CPositionInfo *position_9bb70;
   SrpTradingScheduleState schedule;
   long day_scoped_state;                                                          
   SrpIndicatorHandles indicators;

   bool check_news_filter_init_state;                             
   bool ai_filter_enabled_state;                                 
   int raw_time_offset_9b9e4;                                                             
   long spike_cooldown_seconds;                                     
   int minimum_distance_points;                                     

   uchar raw_byte_96094;
   uint raw_dword_96090;
   uint raw_dword_960ac;
   uchar raw_byte_96084;
   ulong raw_qword_96088;
   ulong raw_qword_960a0;
   ulong raw_qword_960a8;
   uint raw_dword_96098;
   ulong raw_qword_9bb58;
   ulong raw_qword_9bb68;
   uint raw_dword_9bb60;
   ulong raw_qword_9bd80;
   uchar raw_byte_9bd88;
};

void Srp_OnInitConfigureTradeManaged(CTrade &trade,
                                      const int magic,
                                      const int max_slippage)
{
   trade.SetDeviationInPoints((ulong)(long)max_slippage);
   trade.SetExpertMagicNumber((ulong)(long)magic);
}

void Srp_OnInitCreateTradeObjectsManaged(const int magic,
                                         const int max_slippage,
                                         SrpOnInitBootstrapState &state)
{
   state.trade_9bb78=new CTrade;
   Srp_OnInitConfigureTradeManaged(state.trade_9bb78,magic,max_slippage);
   state.position_9bb70=new CPositionInfo;
}

void Srp_OnInitCopyFilterInputSnapshotsManaged(
   const bool check_news_filter_init,
   const bool ai_filter_init,
   SrpOnInitBootstrapState &state)
{
   state.check_news_filter_init_state=check_news_filter_init;
   state.ai_filter_enabled_state=ai_filter_init;
}

int Srp_OnInitComputeTimeOffsetManaged(const int raw_api_low32,
                                       const long local_time,
                                       const long server_time)
{
   const long delta=(long)((ulong)local_time-(ulong)server_time);
   const double hours=(double)delta/3600.0;
   const double rounded=Srp_RoundVolumeUnitsManaged(hours);
   int whole_hours=(int)0x80000000;
   if(MathIsValidNumber(rounded) &&
      rounded>=-2147483648.0 && rounded<2147483648.0)
      whole_hours=(int)rounded;
   const uint seconds=(uint)whole_hours*(uint)3600;
   return (int)(seconds+(uint)raw_api_low32);
}

void Srp_OnInitReadTimeOffsetManaged(SrpOnInitBootstrapState &state)
{
   const int gmt_offset=TimeGMTOffset();
   const long local_time=(long)TimeLocal();
   const long server_time=(long)TimeCurrent();
   state.raw_time_offset_9b9e4=Srp_OnInitComputeTimeOffsetManaged(
      gmt_offset,local_time,server_time);
}

bool Srp_OnInitApplyModeOverridesManaged(SrpOnInitBootstrapState &state)
{
   bool override_active=(MQLInfoInteger((ENUM_MQL_INFO_INTEGER)6)!=0);
   if(!override_active)
      override_active=(MQLInfoInteger((ENUM_MQL_INFO_INTEGER)7)!=0);
   if(!override_active)
      return false;

   state.check_news_filter_init_state=false;
   state.raw_time_offset_9b9e4=0;
   state.ai_filter_enabled_state=false;
   if(state.minimum_distance_points<51)
      state.minimum_distance_points=50;
   return true;
}

void Srp_OnInitSeedScheduleStateManaged(
   const int decoded_day_of_year,
   SrpOnInitBootstrapState &state)
{
   Srp_InitializeTradingScheduleStateManaged(decoded_day_of_year,
                                              state.schedule,
                                              state.day_scoped_state);
}

void Srp_OnInitResetManagedRuntimeStores(SrpOnInitBootstrapState &state)
{
   state.raw_byte_96094=1;
   state.raw_dword_96090=0;
   state.raw_dword_960ac=0;
   state.raw_byte_96084=0;
   state.raw_qword_96088=0;
   state.raw_qword_960a0=0;
   state.raw_qword_960a8=0;
   state.raw_dword_96098=0;
}

void Srp_OnInitResetManagedTradeSlots(SrpOnInitBootstrapState &state)
{
   state.raw_qword_9bb58=0;
   state.raw_qword_9bb68=0;
   state.raw_dword_9bb60=0;
}

int Srp_OnInitMinimumDistanceManaged(const long freeze_level,
                                      const long stops_level,
                                      const long spread)
{

   const long freeze_stops=(freeze_level>stops_level
                            ? freeze_level : stops_level);
   int result=2;
   const int freeze_stops_low32=(int)freeze_stops;
   if(freeze_stops_low32>=3)
      result=freeze_stops_low32;
   if(spread>(long)result)
      result=(int)spread;
   return result;
}

void Srp_OnInitReadMinimumDistanceManaged(const string symbol,
                                           SrpOnInitBootstrapState &state)
{
   const long freeze_level=SymbolInfoInteger(
      symbol,(ENUM_SYMBOL_INFO_INTEGER)32);
   const long stops_level=SymbolInfoInteger(
      symbol,(ENUM_SYMBOL_INFO_INTEGER)31);
   const long spread=SymbolInfoInteger(
      symbol,(ENUM_SYMBOL_INFO_INTEGER)18);
   state.minimum_distance_points=Srp_OnInitMinimumDistanceManaged(
      freeze_level,stops_level,spread);
}

bool Srp_OnInitSetTimerManaged(const bool timer_flag)
{
   return EventSetMillisecondTimer(timer_flag ? 100 : 0);
}

void Srp_OnInitResetSpikeStateManaged(const bool detector_enabled,
                                       const string symbol,
                                       SrpOnInitBootstrapState &state)
{
   state.spike_cooldown_seconds=0;
   if(detector_enabled)
   {
      SymbolInfoDouble(symbol,(ENUM_SYMBOL_INFO_DOUBLE)1);
      TimeCurrent();
   }
}

void Srp_OnInitPrepareChartAndTesterManaged()
{
   TesterHideIndicators(true);

   if(!ChartSetInteger(ChartID(),(ENUM_CHART_PROPERTY_INTEGER)1,0))
   {
   }
}

SrpIndicatorStageResult Srp_OnInitCreateIndicatorsManaged(
   const bool enable_atr,
   const int atr_period,
   const double sar_step,
   SrpOnInitBootstrapState &state)
{
   return Srp_CreateIndicatorStageManaged(enable_atr,atr_period,sar_step,
                                            state.indicators);
}

#endif

struct SrpOnInitFilterSettingsManaged
{
   bool timer_flag_9b9f1;
   string news_url;
   bool report_for_usd;
   bool report_for_eur;
   bool high_category_mode_9605d;
   bool include_speaks_titles_9605e;
   int minutes_before_9c110;
   int minutes_after_9c118;
};

class SrpIOnInitFilterProvidersManaged
{
public:
   virtual void RaiseCalendarCapacityFailure()=0;
};

enum SrpOnInitFilterStageResult
{
   SRP_ONINIT_FILTER_STAGE_COMPLETED=0,
   SRP_ONINIT_FILTER_STAGE_MODE_OVERRIDE,
   SRP_ONINIT_FILTER_STAGE_CALENDAR_FATAL
};

SrpOnInitFilterStageResult Srp_RunOnInitFilterOrchestrationManaged(
   const bool check_news_filter_input,
   const bool ai_filter_input,
   const SrpOnInitFilterSettingsManaged &settings,
   const SrpTimerExternalSettings &external_settings,
   SrpOnInitBootstrapState &bootstrap,
   SrpTimerRuntimeState &state,
   bool &timer_registered_9b9f0,
   SrpIOnInitFilterProvidersManaged &providers)
{
   Srp_OnInitCopyFilterInputSnapshotsManaged(check_news_filter_input,
                                              ai_filter_input,bootstrap);
   state.news_enabled=bootstrap.check_news_filter_init_state;

   const bool mode_override=
      Srp_OnInitApplyModeOverridesManaged(bootstrap);

   state.external_filter.enabled=bootstrap.ai_filter_enabled_state;
   if(mode_override)
   {

      state.news_enabled=false;
      state.news_status=false;
      return SRP_ONINIT_FILTER_STAGE_MODE_OVERRIDE;
   }

   timer_registered_9b9f0=
      Srp_OnInitSetTimerManaged(settings.timer_flag_9b9f1);

   if(bootstrap.ai_filter_enabled_state)
   {

      Print("GeoFilter (MT4) start. Add the URL to: Tools -> Options -> Expert Advisors -> WebRequest: ",
            external_settings.endpoint_base);
   }

   Srp_RunExternalFilterRequest(
      state.external_filter,external_settings.endpoint_base,
      external_settings.product_id,external_settings.ea_version,
      external_settings.signing_secret,external_settings.timeout_enabled);

   state.news_status=false;
   if(!bootstrap.check_news_filter_init_state)
      return SRP_ONINIT_FILTER_STAGE_COMPLETED;

   Srp_FetchNewsXmlManaged(settings.news_url,state.news_fetch,
                            state.news_xml_96248);

   state.news_fetch.last_update_9b9e8=(long)TimeCurrent();

   if(!bootstrap.check_news_filter_init_state)
   {
      state.news_status=false;
      state.news_enabled=false;
      return SRP_ONINIT_FILTER_STAGE_COMPLETED;
   }

   const SrpNewsCalendarResult parse_result=
      Srp_ParseNewsCalendarManaged(
         state.news_xml_96248,
         settings.report_for_usd,settings.report_for_eur,
         settings.high_category_mode_9605d,
         settings.include_speaks_titles_9605e,
         state.cached_news_limit_9b9a0,
         bootstrap.raw_time_offset_9b9e4,
         state.calendar);
   if(parse_result==SRP_NEWS_CALENDAR_CAPACITY_FATAL_PATH)
   {
      providers.RaiseCalendarCapacityFailure();
      return SRP_ONINIT_FILTER_STAGE_CALENDAR_FATAL;
   }

   if(!bootstrap.check_news_filter_init_state)
   {
      state.news_status=false;
      state.news_enabled=false;
      return SRP_ONINIT_FILTER_STAGE_COMPLETED;
   }
   Srp_DeriveNewsWindowStatusManaged(
      bootstrap.check_news_filter_init_state,
      settings.minutes_before_9c110,settings.minutes_after_9c118,
      state.calendar,state.news_status,state.cached_news_limit_9b9a0);

   return SRP_ONINIT_FILTER_STAGE_COMPLETED;
}

#endif
#ifndef SRP_ONINIT_COMPOSITION_MQH
#define SRP_ONINIT_COMPOSITION_MQH

#ifndef SRP_ONINIT_PANEL_CREATION_MQH
#define SRP_ONINIT_PANEL_CREATION_MQH

#ifndef SRP_DEINIT_LIFECYCLE_MQH
#define SRP_DEINIT_LIFECYCLE_MQH

#include <Trade/Trade.mqh>
#include <Trade/PositionInfo.mqh>

void Srp_DeleteTradeAndPositionObjectsManaged(CTrade *trade_9bb78,
                                               CPositionInfo *position_9bb70)
{
   delete trade_9bb78;
   delete position_9bb70;
}

void Srp_DeletePanelObjectsManaged(bool &panel_state_9bb80)
{
   const string suffixes[20]=
   {
      "Background","Profit_Val","Pips_Val","Cnt_Val","News_Val",
      "Spread_Val","Session_Val","Rec_Val","Aggr_Val","News_Val1",
      "News_Val2","News_Val3","News_Val0","StateAIF_Val",
      "RiskAIF_Val","EventAIF_Val","LeftAIF_Val","ReasonAIF_Val",
      "ReasonAIF_Val1","ReasonAIF_Val2"
   };

   for(int index=0;index<20;index++)
   {
      const string object_name="SR_Panel_"+suffixes[index];
      if(ObjectFind(0,object_name)>=0)
         ObjectDelete(0,object_name);
   }

   panel_state_9bb80=false;
}

bool Srp_ResetDeinitLogicalCountsManaged(
   const uint reason,
   SrpManagedArrayInt &activity_ms,
   SrpManagedArrayDouble &sample_bid,
   SrpManagedArrayInt &sample_ms)
{
   if(reason<=(uint)8 && ((uint)0x128&((uint)1<<reason))!=(uint)0)
      return false;
   activity_ms.ResetLogicalCountManaged();
   sample_bid.ResetLogicalCountManaged();
   sample_ms.ResetLogicalCountManaged();
   return true;
}

void Srp_OnDeinitKnownTailManaged(
   const uint reason,
   const SrpIndicatorHandles &handles,
   SrpManagedArrayInt &activity_ms,
   SrpManagedArrayDouble &sample_bid,
   SrpManagedArrayInt &sample_ms,
   bool &panel_state_9bb80)
{

   IndicatorRelease(handles.bands_high);
   IndicatorRelease(handles.bands_low);
   IndicatorRelease(handles.sar);
   IndicatorRelease(handles.atr);

   Comment("");

   if(Srp_ResetDeinitLogicalCountsManaged(reason,activity_ms,sample_bid,sample_ms))
   {
      ObjectsDeleteAll(ChartID(),"#ORD",0,(ENUM_OBJECT)1);
   }

   EventKillTimer();
   Srp_DeletePanelObjectsManaged(panel_state_9bb80);
}

void Srp_OnDeinitManaged(CTrade *trade_9bb78,
                          CPositionInfo *position_9bb70,
                          const uint reason,
                          const SrpIndicatorHandles &handles,
                          SrpManagedArrayInt &activity_ms,
                          SrpManagedArrayDouble &sample_bid,
                          SrpManagedArrayInt &sample_ms,
                          bool &panel_state_9bb80)
{
   Srp_DeleteTradeAndPositionObjectsManaged(trade_9bb78,position_9bb70);
   Srp_OnDeinitKnownTailManaged(reason,handles,activity_ms,
                                sample_bid,sample_ms,
                                panel_state_9bb80);
}

#endif

struct SrpPanelCreationSettingsManaged
{
   bool use_recovery_mode;                                
   bool use_aggressive_mode;                              
};

void Srp_CreatePanelTextLabelManaged(const string object_name,
                                      const string text,
                                      const int x,
                                      const int y,
                                      const int color_value,
                                      const int font_size)
{
   if(ObjectFind(0,object_name)>=0)
      ObjectDelete(0,object_name);

   ObjectCreate(0,object_name,(ENUM_OBJECT)0x66,0,0,0.0);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)0x402,0);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)0x3F4,x);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)0x3F5,y);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)0x3F3,2);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)0,color_value);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)0x3EA,font_size);
   ObjectSetString(0,object_name,(ENUM_OBJECT_PROPERTY_STRING)0x3E9,"Calibri");
   ObjectSetString(0,object_name,(ENUM_OBJECT_PROPERTY_STRING)6,text);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)3,0);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)0xCF,1000);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)10,0);
}

void Srp_CreatePanelBackgroundManaged(const string bitmap_resource_path,
                                       const int base_x,
                                       const int base_y)
{
   const string object_name="SR_Panel_Background";
   if(ObjectFind(0,object_name)>=0)
      ObjectDelete(0,object_name);

   ObjectCreate(0,object_name,(ENUM_OBJECT)0x6A,0,0,0.0);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)0x402,0);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)0x3F4,base_x);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)0x3F5,base_y);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)0x3F3,0);
   ObjectSetString(0,object_name,(ENUM_OBJECT_PROPERTY_STRING)0x3F9,
                   bitmap_resource_path);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)3,0);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)0xCF,0x3E6);
   ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)10,0);
}

void Srp_OnInitBuildPanelObjectsManaged(
   const SrpPanelCreationSettingsManaged &settings,
   bool &panel_created_9bb80,
   const SrpTradingScheduleSettings &schedule,
   const SrpPanelUpdateStateManaged &panel_state)
{

   Srp_DeletePanelObjectsManaged(panel_created_9bb80);

   const int base_x=10;
   const int base_y=20;
   const int label_color=0x00CDCDCD;                                          
   const int normal_font_size=9;                                     
   const int compact_font_size=8;
   ResourceCreate("scalping-robot-pro7.bmp",panel_image_pixels,310,610,0,0,0,COLOR_FORMAT_XRGB_NOALPHA);
   Srp_CreatePanelBackgroundManaged(
      "::scalping-robot-pro7.bmp",
      base_x,base_y);

   const string prefix="SR_Panel_";

   string profit_text=Srp_PanelSignedDoubleManaged(0.0,2,true);
   profit_text+=" ";
   profit_text+=AccountInfoString((ENUM_ACCOUNT_INFO_STRING)36);
   Srp_CreatePanelTextLabelManaged(
      prefix+"Profit_Val",profit_text,
      base_x+0x8C,base_y+0x5D,label_color,normal_font_size);

   string pips_text=Srp_PanelSignedDoubleManaged(0.0,0,true)+" pts";
   Srp_CreatePanelTextLabelManaged(
      prefix+"Pips_Val",pips_text,
      base_x+0x7D,base_y+0x77,label_color,normal_font_size);

   Srp_CreatePanelTextLabelManaged(
      prefix+"Cnt_Val",pips_text,
      base_x+0x8E,base_y+0x90,label_color,normal_font_size);

   Srp_CreatePanelTextLabelManaged(
      prefix+"News_Val",panel_state.news_blocked ? "Blocked" : "Allowed",
      base_x+0x93,base_y+0xAA,label_color,normal_font_size);

   const long spread=SymbolInfoInteger(NULL,(ENUM_SYMBOL_INFO_INTEGER)18);
   Srp_CreatePanelTextLabelManaged(
      prefix+"Spread_Val",DoubleToString((double)spread,0),
      base_x+0xA7,base_y+0xC3,label_color,normal_font_size);

   const datetime session_now=TimeCurrent();
   Srp_CreatePanelTextLabelManaged(
      prefix+"Session_Val",
      Srp_PanelSessionTextManaged(schedule,session_now),
      base_x+0xA7,base_y+0xDC,label_color,normal_font_size);

   Srp_CreatePanelTextLabelManaged(
      prefix+"Rec_Val",settings.use_recovery_mode ? "ON" : "OFF",
      base_x+0xAC,base_y+0xF6,label_color,normal_font_size);
   Srp_CreatePanelTextLabelManaged(
      prefix+"Aggr_Val",settings.use_aggressive_mode ? "ON" : "OFF",
      base_x+0xAC,base_y+0x10F,label_color,normal_font_size);

   const string empty_news_rows="  ";
   Srp_CreatePanelTextLabelManaged(
      prefix+"News_Val0",empty_news_rows,
      base_x+0x14,base_y+0x153,label_color,compact_font_size);
   Srp_CreatePanelTextLabelManaged(
      prefix+"News_Val1",empty_news_rows,
      base_x+0x14,base_y+0x160,label_color,compact_font_size);
   Srp_CreatePanelTextLabelManaged(
      prefix+"News_Val2",empty_news_rows,
      base_x+0x14,base_y+0x16D,label_color,compact_font_size);
   Srp_CreatePanelTextLabelManaged(
      prefix+"News_Val3",empty_news_rows,
      base_x+0x14,base_y+0x17A,label_color,compact_font_size);

   Srp_CreatePanelTextLabelManaged(
      prefix+"StateAIF_Val",
      panel_state.ai_state_allowed ? " TRADING ALLOWED" : " TRADING BLOCKED",
      base_x+0x64,base_y+0x1AD,label_color,normal_font_size);
   Srp_CreatePanelTextLabelManaged(
      prefix+"RiskAIF_Val",panel_state.ai_risk,
      base_x+0x64,base_y+0x1C7,label_color,normal_font_size);
   const string event_text=(panel_state.ai_event=="null"
                            ? "-" : panel_state.ai_event);
   Srp_CreatePanelTextLabelManaged(
      prefix+"EventAIF_Val",event_text,
      base_x+0x64,base_y+0x1E0,label_color,normal_font_size);

   string remaining_text="-";
   if(panel_state.ai_seconds_remaining>0)
   {
      const long rounded_minutes=(panel_state.ai_seconds_remaining+59)/60;
      remaining_text=IntegerToString(rounded_minutes,0,0x55)+" min";
   }
   Srp_CreatePanelTextLabelManaged(
      prefix+"LeftAIF_Val",remaining_text,
      base_x+0x64,base_y+0x1FA,label_color,normal_font_size);

   Srp_CreatePanelTextLabelManaged(
      prefix+"ReasonAIF_Val1","",
      base_x+0x32,base_y+0x225,label_color,compact_font_size);
   Srp_CreatePanelTextLabelManaged(
      prefix+"ReasonAIF_Val2","",
      base_x+0x32,base_y+0x23A,label_color,compact_font_size);
   Srp_CreatePanelTextLabelManaged(
      prefix+"ReasonAIF_Val",panel_state.ai_reason,
      base_x+0x68,base_y+0x212,label_color,normal_font_size);
}

bool Srp_OnInitCreatePanelConditionalManaged(
   const SrpPanelCreationSettingsManaged &settings,
   bool &tester_marker_96170,
   uchar &panel_created_9bb80,
   const SrpTradingScheduleSettings &schedule,
   SrpPanelUpdateStateManaged &panel_state)
{
   tester_marker_96170=(MQLInfoInteger((ENUM_MQL_INFO_INTEGER)6)!=0);
   if(tester_marker_96170 || panel_created_9bb80!=0)
      return false;

   bool cleanup_flag=false;
   Srp_OnInitBuildPanelObjectsManaged(settings,cleanup_flag,
                                       schedule,panel_state);

   panel_created_9bb80=true;
   panel_state.panel_flag_9bb80=1;

   SrpTradeStatisticsValues zero_statistics;
   zero_statistics.closed_deal_cash_total=0.0;
   zero_statistics.rounded_point_total=0.0;
   zero_statistics.matching_entry_deal_count=0;
   Srp_UpdatePanelManaged(zero_statistics,schedule,panel_state);
   return true;
}

#endif
#ifndef SRP_ONINIT_FINAL_TAIL_MQH
#define SRP_ONINIT_FINAL_TAIL_MQH

void Srp_OnInitPrintSuccessManaged(const int magic)
{
   const string magic_text=IntegerToString((long)magic,0,0x20);
   Print("Init EA SCALPING ROBOT PRO with magic "+magic_text);
}

int Srp_OnInitReturnSuccessManaged()
{
   return INIT_SUCCEEDED;
}

#endif

struct SrpOnInitInputsManaged
{
   int magic;
   int max_slippage;
   bool check_news_filter_init;
   bool ai_filter_init;
   bool volatility_spike_detector;
   bool use_recovery_mode;
   bool use_aggressive_mode;
   bool enable_atr_filter;
   int atr_period;
   double sar_step;
};

enum SrpOnInitCompositionResult
{
   SRP_ONINIT_NORMAL_SUCCESS=0,
   SRP_ONINIT_INDICATOR_FAILURE,
   SRP_ONINIT_CALENDAR_CAPACITY_FATAL_PATH,
   SRP_ONINIT_STATISTICS_FATAL_PATH
};

void Srp_OnInitBindPanelStateManaged(
   const SrpTimerRuntimeState &runtime,
   SrpPanelUpdateStateManaged &panel)
{

   panel.color_negative_enabled=true;
   panel.color_positive_enabled=true;
   panel.color_neutral_enabled=true;
   panel.ai_text_color_enabled=true;
   panel.ai_left_color_enabled=true;
   panel.news_enabled=runtime.news_enabled;
   panel.news_blocked=runtime.news_status;
   panel.ai_state_allowed=runtime.external_filter.trading_allowed;
   panel.ai_risk=runtime.external_filter.risk_level;
   panel.ai_reason=runtime.external_filter.reason;
   panel.ai_event=runtime.external_filter.event_id;
   panel.ai_seconds_remaining=runtime.external_filter.seconds_remaining;
   for(int index=0;index<4;index++)
   {
      panel.news_row_time[index]=(datetime)
         runtime.calendar.display_events[index].event_seconds_minus_init_time_offset;
      panel.news_row_country[index]=runtime.calendar.display_events[index].country;
      panel.news_row_title[index]=runtime.calendar.display_events[index].title;
   }
}

SrpOnInitCompositionResult Srp_RunOnInitManaged(
   const SrpOnInitInputsManaged &inputs,
   SrpOnInitFilterSettingsManaged &filter_settings,
   SrpTimerExternalSettings &external_settings,
   SrpTimerRuntimeState &runtime,
   SrpOnInitBootstrapState &bootstrap,
   SrpTradingScheduleSettings &schedule,
   SrpPanelUpdateStateManaged &panel,
   uchar &panel_created_9bb80,
   bool &tester_marker_96170,
   bool &timer_registered_9b9f0,
   long &day_scoped_state_96168,
   SrpIOnInitFilterProvidersManaged &filter_providers,
   int &raw_oninit_result)
{

   Srp_OnInitCreateTradeObjectsManaged(inputs.magic,inputs.max_slippage,
                                        bootstrap);

   const datetime init_time=TimeCurrent();
   MqlDateTime init_parts;
   TimeToStruct(init_time,init_parts);
   bootstrap.day_scoped_state=day_scoped_state_96168;
   Srp_OnInitSeedScheduleStateManaged(init_parts.day_of_year,bootstrap);
   day_scoped_state_96168=bootstrap.day_scoped_state;

   Srp_OnInitResetManagedRuntimeStores(bootstrap);
   Srp_OnInitReadMinimumDistanceManaged(NULL,bootstrap);
   Srp_OnInitResetManagedTradeSlots(bootstrap);
   timer_registered_9b9f0=false;
   Srp_OnInitReadTimeOffsetManaged(bootstrap);

   const SrpOnInitFilterStageResult filter_result=
      Srp_RunOnInitFilterOrchestrationManaged(
         inputs.check_news_filter_init,inputs.ai_filter_init,
         filter_settings,external_settings,bootstrap,runtime,
         timer_registered_9b9f0,filter_providers);
   if(filter_result==SRP_ONINIT_FILTER_STAGE_CALENDAR_FATAL)
   {
      return SRP_ONINIT_CALENDAR_CAPACITY_FATAL_PATH;
   }

   Srp_OnInitResetSpikeStateManaged(inputs.volatility_spike_detector,
                                     NULL,bootstrap);
   Srp_OnInitPrepareChartAndTesterManaged();

   SrpPanelCreationSettingsManaged panel_settings;
   panel_settings.use_recovery_mode=inputs.use_recovery_mode;
   panel_settings.use_aggressive_mode=inputs.use_aggressive_mode;
   Srp_OnInitBindPanelStateManaged(runtime,panel);
   const bool create_branch_ran=Srp_OnInitCreatePanelConditionalManaged(
      panel_settings,tester_marker_96170,panel_created_9bb80,schedule,panel);
   panel.panel_flag_9bb80=panel_created_9bb80;

   if(create_branch_ran)
      panel.panel_flag_9bb80=1;

   SrpTradeStatisticsValues statistics;
   statistics.closed_deal_cash_total=0.0;
   statistics.rounded_point_total=0.0;
   statistics.matching_entry_deal_count=0;
   if(runtime.statistics_enabled)
   {
      const SrpTradeStatisticsResult statistics_result=
         Srp_ComputeTradeStatisticsManaged(inputs.magic,statistics);
      if(statistics_result==SRP_TRADE_STATISTICS_DIVISION_FATAL_PATH)
      {
         return SRP_ONINIT_STATISTICS_FATAL_PATH;
      }
   }
   Srp_UpdateTimerPanelManaged(statistics,runtime,schedule,panel);

   const int indicator_result=
      Srp_CreateIndicatorStageWithDiagnosticsManaged(
         inputs.enable_atr_filter,inputs.atr_period,inputs.sar_step,
         bootstrap.indicators);
   if(indicator_result<0)
   {

      bootstrap.raw_qword_9bd80=0;
      bootstrap.raw_byte_9bd88=0;
      raw_oninit_result=-1;
      return SRP_ONINIT_INDICATOR_FAILURE;
   }

   Srp_OnInitPrintSuccessManaged(inputs.magic);
   raw_oninit_result=Srp_OnInitReturnSuccessManaged();
   return SRP_ONINIT_NORMAL_SUCCESS;
}

#endif

#endif // SRP_CLEAN_ONINIT_DEINIT_MQH
