//+------------------------------------------------------------------+
//| TesterSarPipeline.mqh                                            |
//| 模块：Tester SAR 主流水线调度                                           |
//+------------------------------------------------------------------+
/// @file TesterSarPipeline.mqh
/// @brief 将 OnTick 行情前置、持仓扫描、风控防护与 SAR 派发串联为统一流水线。
/// @note 无损提取自 SRP_TESTER_SAR_PIPELINE_MQH 尾部调度实现。
#ifndef SRP_CLEAN_TESTER_SAR_PIPELINE_MQH
#define SRP_CLEAN_TESTER_SAR_PIPELINE_MQH

struct SrpTesterSarPipelineSettings
{
   string runtime_symbol;
   int magic;
   bool hidden_stop_loss;
   bool hidden_take_profit;
   bool trade_suppressed;
   bool sar_enabled_9be98;
   int minimum_distance_points;
   bool timer_registered_9b9f0;
   bool trade_object_available;

   SrpTimerNewsSettings news;
   SrpTimerExternalSettings external_filter;
   SrpTradingScheduleSettings schedule;

   int lot_mode;
   double lots;
   double risk;
   bool activity_enabled;
   int activity_period_seconds;
   bool spike_detector_enabled;
   int spike_window1_seconds;
   int spike_threshold1_points;
   int spike_window2_seconds;
   int spike_threshold2_points;
   int spike_window3_seconds;
   int spike_threshold3_points;
   int spike_cooldown_minutes;

   double point;
   int digits;
   uchar window_seconds_96078;
   bool array_control_96094;

   int total_sl_input;
   double max_loss_input;
   double lots_limit_factor_8db18;
   double order_margin_seed_8da98;
   double order_mathmod_divisor_8dae8;

   int max_orders_9be88;
   int trade_direction_9be30;
   double k_8db28;
   double k2_8db48;
   int max_slippage_9bf08;
   string order_comment;
};

struct SrpTesterSarPipelineState
{
   bool stopout_latch_9bb54;
   long day_scoped_storage_96168;
   int last_error_state_9bd10;

   SrpPendingOrderCleanupScratch pending_scratch;
   SrpTimerRuntimeState timer_state;
   SrpPanelUpdateStateManaged panel_state;
   SrpTradingScheduleState schedule_state;

   int state_96080;
   int state_9607c;
   uchar flag_96084;
   int sample_count_96090;
   double live_spread_96088;
   SrpDynamicProtectionScratch dynamic_scratch;
   SrpPositionEntryCollector entry_collector;
   long cooldown_time_seconds;
   int last_buy_timestamp_960a8;
   int last_sell_timestamp_96098;
};

enum SrpTesterSarPipelineStatus
{
   SRP_TESTER_SAR_PIPELINE_CALLBACK_COMPLETED=0,
   SRP_TESTER_SAR_PIPELINE_NON_SAR_CONTINUATION_REQUIRED,
   SRP_TESTER_SAR_PIPELINE_PREFIX_FATAL_PATH,
   SRP_TESTER_SAR_PIPELINE_PREFIX_EXIT_BOUNDARY,
   SRP_TESTER_SAR_PIPELINE_CONTINUATION_EXIT_BOUNDARY,
   SRP_TESTER_SAR_PIPELINE_ROUTE_OPEN
};

struct SrpTesterSarPipelineResult
{
   SrpTesterSarPipelineStatus status;
   bool callback_completed;
   int next_initial_route;
   SrpTickPrefixResult prefix;
   SrpPrePositionPreludeResult prelude;
   SrpTesterSarContinuationResult continuation;
   SrpDynamicPositionScanResult dynamic_scan;
   SrpTesterSarRouteResult route;
};

SrpTesterSarPipelineStatus Srp_RunTesterSarPipelineManaged(
   CTrade &trade,
   CPositionInfo *position,
   const SrpTesterSarPipelineSettings &settings,
   SrpTesterSarPipelineState &state,
   SrpIndicatorHandles &indicator_handles,
   SrpManagedArrayInt &activity_ms,
   SrpManagedArrayInt &sample_ms,
   SrpManagedArrayDouble &sample_bid,
   double &spread_history_960b0[],
   double &price_samples_960f0[],
   int &second_samples_96130[],
   SrpTesterSarPipelineResult &out)
{
   out.status=SRP_TESTER_SAR_PIPELINE_ROUTE_OPEN;
   out.callback_completed=false;
   out.next_initial_route=0;

   const SrpTickPrefixStatus prefix_status=Srp_RunOnTickPrefixManaged(
      trade,settings.runtime_symbol,settings.magic,
      settings.hidden_stop_loss,settings.hidden_take_profit,
      settings.trade_suppressed,settings.minimum_distance_points,
      settings.timer_registered_9b9f0,state.stopout_latch_9bb54,
      state.day_scoped_storage_96168,state.pending_scratch,state.timer_state,
      state.panel_state,settings.news,settings.external_filter,
      settings.schedule,state.schedule_state,out.prefix);

   if(prefix_status==SRP_TICK_PREFIX_ACCOUNT_EXIT ||
      prefix_status==SRP_TICK_PREFIX_QUOTE_FAILED)
   {
      out.status=SRP_TESTER_SAR_PIPELINE_CALLBACK_COMPLETED;
      out.callback_completed=true;
      return out.status;
   }
   if(prefix_status==SRP_TICK_PREFIX_TIMER_FATAL_PATH)
   {
      out.status=SRP_TESTER_SAR_PIPELINE_PREFIX_FATAL_PATH;
      return out.status;
   }
   if(prefix_status!=SRP_TICK_PREFIX_QUOTE_READY)
   {
      out.status=SRP_TESTER_SAR_PIPELINE_PREFIX_EXIT_BOUNDARY;
      return out.status;
   }

   const SrpPrePositionPreludeStatus prelude_status=
      Srp_RunOnTickPrePositionPreludeManaged(
         true,out.prefix.tick,settings.runtime_symbol,
         state.last_error_state_9bd10,settings.sar_enabled_9be98,
         settings.lot_mode,settings.lots,settings.risk,
         settings.activity_enabled,
         settings.activity_period_seconds,activity_ms,
         settings.spike_detector_enabled,settings.spike_window1_seconds,
         settings.spike_threshold1_points,settings.spike_window2_seconds,
         settings.spike_threshold2_points,settings.spike_window3_seconds,
         settings.spike_threshold3_points,settings.spike_cooldown_minutes,
         settings.point,sample_ms,sample_bid,state.cooldown_time_seconds,
         out.prelude);

   if(prelude_status==SRP_PREPOSITION_CONTINUE_TO_FIRST_PASS)
   {
      out.status=SRP_TESTER_SAR_PIPELINE_NON_SAR_CONTINUATION_REQUIRED;
      out.next_initial_route=0x6FEFE;
      return out.status;
   }
   if(prelude_status==SRP_PREPOSITION_TESTER_SAR_VOLUME_REJECTED ||
      prelude_status==SRP_PREPOSITION_TESTER_SAR_MARGIN_REJECTED)
   {
      out.status=SRP_TESTER_SAR_PIPELINE_CALLBACK_COMPLETED;
      out.callback_completed=true;
      out.next_initial_route=0x7515B;
      return out.status;
   }
   if(prelude_status!=SRP_PREPOSITION_TESTER_SAR_CONTINUATION_OPEN)
   {
      out.status=SRP_TESTER_SAR_PIPELINE_PREFIX_EXIT_BOUNDARY;
      out.next_initial_route=out.prelude.unresolved_route;
      return out.status;
   }

   const SrpTesterSarContinuationStatus continuation_status=
      Srp_RunTesterSarContinuationManaged(
         trade,position,settings.trade_object_available,(long)settings.magic,
         out.prefix.tick,settings.point,settings.digits,
         settings.minimum_distance_points,state.state_96080,state.state_9607c,
         state.flag_96084,settings.array_control_96094,
         state.sample_count_96090,settings.window_seconds_96078,
         spread_history_960b0,price_samples_960f0,second_samples_96130,
         state.live_spread_96088,state.dynamic_scratch,out.dynamic_scan,
         out.continuation);

   if(continuation_status==SRP_TESTER_SAR_ACCOUNT_ORDER_CAPACITY_EXIT)
   {
      out.status=SRP_TESTER_SAR_PIPELINE_CALLBACK_COMPLETED;
      out.callback_completed=true;
      out.next_initial_route=out.continuation.next_initial_route;
      return out.status;
   }

   if(continuation_status!=SRP_TESTER_SAR_POST_SCAN_CONTINUATION_REQUIRED)
   {
      out.status=SRP_TESTER_SAR_PIPELINE_CONTINUATION_EXIT_BOUNDARY;
      out.next_initial_route=out.continuation.next_initial_route;
      return out.status;
   }

   const SrpTesterSarRouteStatus route_status=
      Srp_CompleteTesterSarRouteAfterDynamicScanManaged(
         trade,out.dynamic_scan,settings.total_sl_input,
         settings.max_loss_input,settings.lots,
         settings.lots_limit_factor_8db18,settings.point,
         settings.runtime_symbol,settings.runtime_symbol,settings.magic,
         settings.hidden_stop_loss,settings.hidden_take_profit,
         settings.trade_suppressed,settings.minimum_distance_points,
         settings.order_margin_seed_8da98,
         settings.order_mathmod_divisor_8dae8,state.pending_scratch,
         state.entry_collector,out.prelude.first_normalized_volume,
         out.prefix.schedule_allows_entries,
         (uchar)((ulong)state.day_scoped_storage_96168&255),
         settings.max_orders_9be88,settings.trade_direction_9be30,
         out.dynamic_scan.step27_movement,settings.k_8db28,settings.k2_8db48,
         state.state_9607c,settings.minimum_distance_points,
         settings.window_seconds_96078,settings.trade_object_available,settings.point,
         out.prefix.tick,indicator_handles.sar,settings.runtime_symbol,
         settings.magic,settings.max_slippage_9bf08,settings.order_comment,
         state.last_buy_timestamp_960a8,state.last_sell_timestamp_96098,
         out.route);

   if(route_status==SRP_TESTER_SAR_ROUTE_CALLBACK_COMPLETED)
   {
      out.status=SRP_TESTER_SAR_PIPELINE_CALLBACK_COMPLETED;
      out.callback_completed=true;
      out.next_initial_route=out.route.next_initial_route;
      return out.status;
   }

   out.status=SRP_TESTER_SAR_PIPELINE_ROUTE_OPEN;
   out.next_initial_route=out.route.next_initial_route;
   return out.status;
}

#endif // SRP_CLEAN_TESTER_SAR_PIPELINE_MQH
