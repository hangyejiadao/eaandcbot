//+------------------------------------------------------------------+
//| InputAdapters.mqh                                                |
//| 模块：输入参数适配器                                                     |
//+------------------------------------------------------------------+
/// @file InputAdapters.mqh
/// @brief 将外部 input 参数映射为各能力模块使用的内部配置结构体。
/// @note 无损提取自原 SRP_INPUT_ADAPTERS_MQH 尾部适配器函数。
#ifndef SRP_CLEAN_INPUT_ADAPTERS_MQH
#define SRP_CLEAN_INPUT_ADAPTERS_MQH

void Srp_LoadEntryFilterInputs(
   const string runtime_symbol,
   const ENUM_TIMEFRAMES runtime_timeframe,
   const int runtime_atr_handle,
   const long runtime_spike_cooldown,
   const int runtime_tick_activity_count,
   SrpEntryFilterInputs &settings)
{
   settings.symbol=runtime_symbol;
   settings.timeframe=runtime_timeframe;
   settings.atr_handle=runtime_atr_handle;
   settings.global_block_timestamp=runtime_spike_cooldown;
   settings.tick_activity_counter=runtime_tick_activity_count;
   settings.enable_spread_protection=EnableSpreadProtection;
   settings.max_spread_for_trading=MaxSpreadForTrading;
   settings.enable_candle_size_filter=EnableCandleSizeFilter;
   settings.candle_lookback=CandleLookback;
   settings.max_candle_size_multiplier=MaxCandleSizeMultiplier;
   settings.use_current_candle=UseCurrentCandle;
   settings.enable_atr_filter=EnableATRFilter;
   settings.min_atr_multiplier=MinATRMultiplier;
   settings.max_atr_multiplier=MaxATRMultiplier;
   settings.atr_lookback=ATRLookback;
   settings.enable_tick_activity_filter=EnableTickActivityFilter;
   settings.min_ticks_per_time_period=MinTicksPerTimePeriod;
   settings.tick_activity_period=TickActivityPeriod;
}

void Srp_LoadEntryOrderConfiguration(
   const string runtime_symbol,SrpEntryOrderInputs &settings)
{
   settings.symbol=runtime_symbol;
   settings.magic=Magic;
   settings.comment=tcomment;
   settings.max_slippage=MaxSlippage;
   settings.lot_mode=(int)LotMode;
   settings.lots=Lots;
   settings.risk=Risk;
   settings.recovery_multiplier=RecoveryMultiplier;
   settings.recovery_enabled=UseRecoveryMode;
   settings.aggressive_enabled=UseAggresiveMode;
   settings.aggressive_multiplier=AggresiveMultiplier;
   settings.dynamic_increase_enabled=DynamicLotIncrease;
   settings.lot_increase=LotIncrease;
   settings.increase_from_index=StartIncreaseFromOrder;
   settings.entry_distance_points=EntryDistance;

}

void Srp_LoadTradingScheduleInputs(SrpTradingScheduleSettings &settings)
{
   settings.trading_during_holidays=TradingDuringHolidays;
   settings.trading_nonfarm_friday=TradingNonFarmFriday;
   settings.all_sessions=AllSessions;
   settings.trading_24h=Trading24h;
   settings.sydney_session=SydneySession;
   settings.tokyo_session=TokyoSession;
   settings.london_session=LondonSession;
   settings.new_york_session=NewYorkSession;
   settings.monday=Monday;
   settings.monday_start=MondayStartTime;
   settings.monday_end=MondayEndTime;
   settings.tuesday=Tuesday;
   settings.tuesday_start=TuesdayStartTime;
   settings.tuesday_end=TuesdayEndTime;
   settings.wednesday=Wednesday;
   settings.wednesday_start=WednesdayStartTime;
   settings.wednesday_end=WednesdayEndTime;
   settings.thursday=Thursday;
   settings.thursday_start=ThursdayStartTime;
   settings.thursday_end=ThursdayEndTime;
   settings.friday=Friday;
   settings.friday_start=FridayStartTime;
   settings.friday_end=FridayEndTime;

}

void Srp_LoadTesterSarDeclaredInputsManaged(
   SrpTesterSarPipelineSettings &settings)
{
   settings.magic=Magic;
   settings.hidden_stop_loss=HiddenStopLoss;
   settings.hidden_take_profit=HiddenTakeProfit;
   settings.sar_enabled_9be98=SAR;
   settings.lot_mode=(int)LotMode;
   settings.lots=Lots;
   settings.risk=Risk;
   settings.activity_enabled=EnableTickActivityFilter;
   settings.activity_period_seconds=TickActivityPeriod;
   settings.spike_detector_enabled=EnableVolatilitySpikeDetector;
   settings.spike_window1_seconds=SpikeWindow1;
   settings.spike_threshold1_points=SpikeThreshold1;
   settings.spike_window2_seconds=SpikeWindow2;
   settings.spike_threshold2_points=SpikeThreshold2;
   settings.spike_window3_seconds=SpikeWindow3;
   settings.spike_threshold3_points=SpikeThreshold3;
   settings.spike_cooldown_minutes=SpikeCooldownMinutes;
   settings.total_sl_input=totalSL;
   settings.max_loss_input=maxLoss;
   settings.max_orders_9be88=maxOrders;
   settings.trade_direction_9be30=(int)TradeDirection;
   settings.max_slippage_9bf08=MaxSlippage;
   settings.order_comment=tcomment;
   settings.news.report_usd=ReportForUSD;
   settings.news.report_eur=ReportForEUR;
   Srp_LoadTradingScheduleInputs(settings.schedule);
}

void Srp_LoadTimerDeclaredInputsManaged(SrpTimerRuntimeState &state)
{
   state.daily_profit_threshold=DailyProfit;
   state.magic=Magic;
   state.hidden_stop_loss=HiddenStopLoss;
   state.hidden_take_profit=HiddenTakeProfit;
   state.news_condition_9c110=doNotTradeBeforeInMinutes;
   state.news_condition_9c118=doNotTradeAfterInMinutes;
}

void Srp_LoadOnInitDeclaredFilterInputsManaged(
   SrpOnInitFilterSettingsManaged &settings)
{
   settings.report_for_usd=ReportForUSD;
   settings.report_for_eur=ReportForEUR;
   settings.minutes_before_9c110=doNotTradeBeforeInMinutes;
   settings.minutes_after_9c118=doNotTradeAfterInMinutes;
}

void Srp_LoadOnInitDeclaredInputsManaged(SrpOnInitInputsManaged &inputs)
{
   inputs.magic=Magic;
   inputs.max_slippage=MaxSlippage;
   inputs.check_news_filter_init=CheckNewsFilterInit;
   inputs.ai_filter_init=AIFilterInit;
   inputs.volatility_spike_detector=EnableVolatilitySpikeDetector;
   inputs.use_recovery_mode=UseRecoveryMode;
   inputs.use_aggressive_mode=UseAggresiveMode;
   inputs.enable_atr_filter=EnableATRFilter;
   inputs.atr_period=ATRPeriod;

}

#endif // SRP_CLEAN_INPUT_ADAPTERS_MQH
