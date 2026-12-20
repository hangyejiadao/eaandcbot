//+------------------------------------------------------------------+
//| RuntimeBindings.mqh                                              |
//| 模块：运行时绑定与全局过滤状态                                                |
//+------------------------------------------------------------------+
/// @file RuntimeBindings.mqh
/// @brief 负责初始化外部签名/日历来源地址、绑定已完成 OnInit 的状态到流水线以及初始化过滤全局变量。
/// @note 无损提取自 SRP_RUNTIME_BINDINGS_MQH 与 SRP_ONINIT_FILTER_GLOBAL_STATE_MQH。
#ifndef SRP_CLEAN_RUNTIME_BINDINGS_MQH
#define SRP_CLEAN_RUNTIME_BINDINGS_MQH

#ifndef SRP_RUNTIME_BINDINGS_MQH
#define SRP_RUNTIME_BINDINGS_MQH

string Srp_InitialNewsSourceUrlManaged()
{
   return "https://nfs.faireconomy.media/ff_calendar_thisweek.xml?version=8b0435f0e4bbe1a533d6c4f47399909f";
}

string Srp_InitialExternalSigningMaterialManaged()
{
   return "295ac1555c6b91bd6b4c98092782d97a7f9655a93e5210fb";
}

void Srp_InitializeTesterSarFixedStateManaged(
   SrpTesterSarPipelineSettings &settings,
   SrpTesterSarPipelineState &state,
   SrpOnInitInputsManaged &oninit_inputs)
{
   settings.order_margin_seed_8da98=100.0;
   settings.order_mathmod_divisor_8dae8=2.0;
   settings.lots_limit_factor_8db18=200.0;
   settings.k_8db28=60.0;
   settings.k2_8db48=-60.0;

   state.state_96080=15;
   state.state_9607c=10;
   settings.window_seconds_96078=1;
   state.timer_state.statistics_enabled=true;
   oninit_inputs.sar_step=0.2;                                              
   Srp_InitializeSessionHourBounds(settings.schedule);

   state.panel_state.color_positive_enabled=true;
   state.panel_state.color_negative_enabled=true;
   state.panel_state.color_neutral_enabled=true;
   state.panel_state.ai_text_color_enabled=true;
   state.panel_state.ai_left_color_enabled=true;
}

void Srp_BindCompletedOnInitToTesterSarManaged(
   const SrpOnInitBootstrapState &bootstrap,
   const SrpOnInitFilterSettingsManaged &filter_settings,
   const bool timer_registered_9b9f0,
   const string runtime_symbol,
   const double runtime_point,
   const int runtime_digits,
   SrpTesterSarPipelineSettings &settings,
   SrpTesterSarPipelineState &state)
{
   settings.runtime_symbol=runtime_symbol;
   settings.point=runtime_point;
   settings.digits=runtime_digits;
   settings.minimum_distance_points=bootstrap.minimum_distance_points;
   settings.timer_registered_9b9f0=timer_registered_9b9f0;
   settings.trade_object_available=(bootstrap.trade_9bb78!=NULL);
   settings.array_control_96094=(bootstrap.raw_byte_96094!=0);
   settings.news.url=filter_settings.news_url;
   settings.news.report_usd=filter_settings.report_for_usd;
   settings.news.report_eur=filter_settings.report_for_eur;
   settings.news.high_category_mode=filter_settings.high_category_mode_9605d;
   settings.news.include_speaks_titles=filter_settings.include_speaks_titles_9605e;
   settings.news.time_offset_seconds_9b9e4=bootstrap.raw_time_offset_9b9e4;

   state.schedule_state=bootstrap.schedule;
   state.day_scoped_storage_96168=bootstrap.day_scoped_state;
   state.cooldown_time_seconds=bootstrap.spike_cooldown_seconds;
   state.flag_96084=bootstrap.raw_byte_96084;
   state.sample_count_96090=(int)bootstrap.raw_dword_96090;
   SrpVolumeDoubleBits spread_bits;
   spread_bits.bits=bootstrap.raw_qword_96088;
   state.live_spread_96088=spread_bits.value;
   state.last_buy_timestamp_960a8=(int)(uint)bootstrap.raw_qword_960a8;
   state.last_sell_timestamp_96098=(int)bootstrap.raw_dword_96098;
}

#endif
#ifndef SRP_ONINIT_FILTER_GLOBAL_STATE_MQH
#define SRP_ONINIT_FILTER_GLOBAL_STATE_MQH

void Srp_InitializeOnInitFilterGlobalsManaged(
   const string &news_url,
   const string &signing_secret,
   const bool report_for_usd_input,
   const bool report_for_eur_input,
   const int minutes_before_input_9c110,
   const int minutes_after_input_9c118,
   SrpOnInitFilterSettingsManaged &oninit_settings,
   SrpTimerExternalSettings &external_settings,
   SrpTimerRuntimeState &runtime_state,
   bool &timer_registered_9b9f0)
{

   runtime_state.news_fetch.four_hour_throttle_9b99c=true;
   runtime_state.cached_news_limit_9b9a0=1000;

   timer_registered_9b9f0=false;
   oninit_settings.timer_flag_9b9f1=true;

   oninit_settings.high_category_mode_9605d=true;
   oninit_settings.include_speaks_titles_9605e=true;
   oninit_settings.news_url=news_url;
   oninit_settings.report_for_usd=report_for_usd_input;
   oninit_settings.report_for_eur=report_for_eur_input;
   oninit_settings.minutes_before_9c110=minutes_before_input_9c110;
   oninit_settings.minutes_after_9c118=minutes_after_input_9c118;

   Srp_InitializeExternalFilterGlobalsManaged(
      runtime_state.external_filter);
   Srp_InitializeExternalPublicSettingsManaged(external_settings);
   external_settings.signing_secret=signing_secret;
}

#endif

#endif // SRP_CLEAN_RUNTIME_BINDINGS_MQH
