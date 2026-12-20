//+------------------------------------------------------------------+
//| EntryFilters.mqh                                                 |
//| 模块：手数量化与入场过滤器                                                  |
//+------------------------------------------------------------------+
/// @file EntryFilters.mqh
/// @brief 负责成交量取整量化、K线波幅/ATR/点差等入场过滤评估。
/// @note 内部保留原始 SRP_ENTRY_FILTERS_MQH 逻辑，行为与原 EA 完全一致。
#ifndef SRP_CLEAN_ENTRY_FILTERS_MQH
#define SRP_CLEAN_ENTRY_FILTERS_MQH

#ifndef SRP_ENTRY_FILTERS_MQH
#define SRP_ENTRY_FILTERS_MQH

#ifndef SRP_VOLUME_QUANTIZATION_MQH
#define SRP_VOLUME_QUANTIZATION_MQH

union SrpVolumeDoubleBits
{
   double value;
   ulong bits;
};

double Srp_RoundVolumeUnitsManaged(const double value)
{
   SrpVolumeDoubleBits item;
   item.value=value;
   const ulong sign_mask=0x8000000000000000;
   const int exponent=(int)((item.bits>>52)&0x7ff);
   if(exponent>1074)
      return exponent==2047 ? value+value : value;
   if(exponent<=1022)
   {
      const ulong sign=item.bits&sign_mask;
      item.bits=exponent==1022 ? sign|0x3ff0000000000000 : sign;
      return item.value;
   }

   const int shift=exponent-1023;
   ulong fraction_bits=item.bits<<shift;
   fraction_bits=fraction_bits<<12;
   if(fraction_bits!=0)
   {
      const ulong half=0x0008000000000000>>shift;
      const long signed_mask=(long)0xfff0000000000000;
      const ulong mask=(ulong)(signed_mask>>shift);
      item.bits=(item.bits+half)&mask;
   }
   return item.value;
}

long Srp_TruncateVolumeUnits64(const double value)
{
   SrpVolumeDoubleBits item;
   item.value=value;

   if(((item.bits>>52)&0x7ff)>=1086)
      return (long)0x8000000000000000;
   return (long)value;
}

int Srp_TruncateVolumeUnits32Managed(const double value)
{

   if(!(value>=-2147483648.0 && value<2147483648.0))
      return (int)0x80000000;
   return (int)value;
}

double Srp_QuantizeEntryVolume(const double runtime_local,const string symbol)
{
   double step=SymbolInfoDouble(symbol,SYMBOL_VOLUME_STEP);
   if(step==0.0)
      step=1.0;                                                   

   double units=Srp_RoundVolumeUnitsManaged(runtime_local/step);
   units=units*step;
   units=units/step;
   const long whole=Srp_TruncateVolumeUnits64(units);
   if(whole!=(long)0x8000000000000000)
   {
      const double whole_value=(double)whole;
      const double bias=units>0.0 ? 0.5000001 : -0.5000001;
      const long fraction=Srp_TruncateVolumeUnits64(units-whole_value+bias);
      units=(double)fraction+whole_value;
   }

   double volume=units*step;
   const double maximum=SymbolInfoDouble(symbol,SYMBOL_VOLUME_MAX);
   if(volume>=maximum)
      volume=SymbolInfoDouble(symbol,SYMBOL_VOLUME_MAX);
   const double minimum=SymbolInfoDouble(symbol,SYMBOL_VOLUME_MIN);
   if(minimum>=volume)
      volume=SymbolInfoDouble(symbol,SYMBOL_VOLUME_MIN);
   return volume;
}

#endif

enum SrpEntryFilterResult
{
   SRP_FILTERS_PASS=0,
   SRP_FILTERS_GLOBAL_BLOCK,
   SRP_FILTERS_SPREAD,
   SRP_FILTERS_CANDLE_SIZE,
   SRP_FILTERS_ATR,
   SRP_FILTERS_TICK_ACTIVITY,
   SRP_FILTERS_LOOKBACK_ZERO
};

struct SrpEntryFilterInputs
{
   long global_block_timestamp;
   string symbol;
   ENUM_TIMEFRAMES timeframe;

   bool enable_spread_protection;
   int max_spread_for_trading;

   bool enable_candle_size_filter;
   int candle_lookback;
   double max_candle_size_multiplier;
   bool use_current_candle;

   bool enable_atr_filter;
   int atr_handle;
   double min_atr_multiplier;
   double max_atr_multiplier;
   int atr_lookback;

   bool enable_tick_activity_filter;
   int tick_activity_counter;
   int min_ticks_per_time_period;
   int tick_activity_period;
};

double Srp_NormalizeFilterValue(const double value,const string symbol)
{
   const long raw_digits=SymbolInfoInteger(symbol,(ENUM_SYMBOL_INFO_INTEGER)17);
   const uint unsigned_digits=(uint)raw_digits;
   const int precision=(unsigned_digits<11 ? (int)unsigned_digits : 11);
   const double scale_table[12]={1.0,10.0,100.0,1000.0,10000.0,100000.0,
                                 1000000.0,10000000.0,100000000.0,
                                 1000000000.0,10000000000.0,100000000000.0};
   const double scale=scale_table[precision];
   const long whole=Srp_TruncateVolumeUnits64(value);
   if(whole==(long)0x8000000000000000)
      return value;
   const double integer_part=(double)whole;
   const double sign_bias=(value>0.0 ? 0.5000001 : -0.5000001);
   const double rounded_fraction=(double)Srp_TruncateVolumeUnits64(
      ((value-integer_part)*scale)+sign_bias);
   return rounded_fraction/scale+integer_part;
}

void Srp_PrintFilterRangeBlockedManaged(const string label,
                                         const double managed,
                                         const double threshold)
{
   const string managed_text=DoubleToString(managed,_Digits);
   const string threshold_text=DoubleToString(threshold,_Digits);
   const string message=label+managed_text+" vs "+threshold_text+
                        "] blocked new signal";
   Print(message);
}

double Srp_CopyHighValue(const string symbol,const ENUM_TIMEFRAMES timeframe,
                         const int shift)
{
   double output[1];
   const int copied=CopyHigh(symbol,timeframe,shift,1,output);
   if(copied<=0)
      return 0.0;
   return output[0];
}

double Srp_CopyLowValue(const string symbol,const ENUM_TIMEFRAMES timeframe,
                        const int shift)
{
   double output[1];
   const int copied=CopyLow(symbol,timeframe,shift,1,output);
   if(copied<=0)
      return 0.0;
   return output[0];
}

double Srp_CopyIndicatorBufferValue(const int handle,const int buffer_index,
                                    const int shift,
                                    const string diagnostic_context)
{
   double output[1];
   ResetLastError();
   const int copied=CopyBuffer(handle,buffer_index,shift,1,output);
   if(copied<0)
   {

      const string error_prefix="Error copying "+diagnostic_context+
                                " data for buffer - error:";
      const int copy_error=GetLastError();
      const string error_text=IntegerToString((long)copy_error,0,32);
      const string error_message=error_prefix+error_text+"!!";
      Print(error_message);
      return 0.0;
   }
   return Srp_NormalizeFilterValue(output[0],_Symbol);
}

double Srp_CopyAtrValue(const int handle,const int shift)
{
   return Srp_CopyIndicatorBufferValue(handle,0,shift,
                                       "ATR");
}

int Srp_RaiseZeroLookbackManaged(const int numerator,const int denominator)
{
   int source[1],copied[1];
   source[0]=denominator;
   ArrayCopy(copied,source,0,0,1);
   const int divisor=copied[0];
   const int result=numerator/divisor;
   return result;
}

SrpEntryFilterResult Srp_EvaluateEntryFilters(
   const SrpEntryFilterInputs &settings)
{
   if(settings.global_block_timestamp!=0)
   {
      Print("Volatility Spike Detector blocked new signal");
      return SRP_FILTERS_GLOBAL_BLOCK;
   }

   if(settings.enable_spread_protection)
   {

      const long spread=SymbolInfoInteger(settings.symbol,
                                          (ENUM_SYMBOL_INFO_INTEGER)18);
      if(spread>(long)settings.max_spread_for_trading)
      {
         Print("Max Spread blocked new signal");
         return SRP_FILTERS_SPREAD;
      }
   }

   if(settings.enable_candle_size_filter)
   {
      const int selected_shift=(settings.use_current_candle ? 0 : 1);
      const int baseline_first_shift=(settings.use_current_candle ? 1 : 2);

      const double selected_high=Srp_NormalizeFilterValue(
         Srp_CopyHighValue(settings.symbol,settings.timeframe,selected_shift),
         settings.symbol);
      const double selected_low=Srp_NormalizeFilterValue(
         Srp_CopyLowValue(settings.symbol,settings.timeframe,selected_shift),
         settings.symbol);
      const double selected_delta=selected_high-selected_low;

      double baseline_sum=0.0;
      for(int shift=baseline_first_shift;shift<=settings.candle_lookback;++shift)
      {
         const double high=Srp_NormalizeFilterValue(
            Srp_CopyHighValue(settings.symbol,settings.timeframe,shift),settings.symbol);
         const double low=Srp_NormalizeFilterValue(
            Srp_CopyLowValue(settings.symbol,settings.timeframe,shift),settings.symbol);
         baseline_sum+=high-low;
      }

      if(settings.candle_lookback==0)
         return (SrpEntryFilterResult)(SRP_FILTERS_LOOKBACK_ZERO+
            Srp_RaiseZeroLookbackManaged(settings.tick_activity_counter,
                                          settings.candle_lookback));

      const double average=baseline_sum/(double)settings.candle_lookback;
      const double threshold=settings.max_candle_size_multiplier*average;
      if(selected_delta>threshold)
      {
         Srp_PrintFilterRangeBlockedManaged("Max Candle Size [",
                                              selected_delta,average);
         return SRP_FILTERS_CANDLE_SIZE;
      }
   }

   if(settings.enable_atr_filter)
   {
      const double current_atr=Srp_CopyAtrValue(settings.atr_handle,0);
      double baseline_sum=0.0;
      for(int shift=1;shift<=settings.atr_lookback;++shift)
         baseline_sum+=Srp_CopyAtrValue(settings.atr_handle,shift);

      if(settings.atr_lookback==0)
         return (SrpEntryFilterResult)(SRP_FILTERS_LOOKBACK_ZERO+
            Srp_RaiseZeroLookbackManaged(settings.tick_activity_counter,
                                          settings.atr_lookback));

      const double average=baseline_sum/(double)settings.atr_lookback;
      const double minimum_threshold=settings.min_atr_multiplier*average;
      if(minimum_threshold>current_atr)
      {
         Srp_PrintFilterRangeBlockedManaged("Low Liquidity Filter [",
                                              current_atr,average);
         return SRP_FILTERS_ATR;
      }
      const double maximum_threshold=settings.max_atr_multiplier*average;
      if(current_atr>maximum_threshold)
      {
         Srp_PrintFilterRangeBlockedManaged("High Liquidity Filter [",
                                              current_atr,average);
         return SRP_FILTERS_ATR;
      }
   }

   if(settings.enable_tick_activity_filter
      && settings.tick_activity_counter<settings.min_ticks_per_time_period)
   {
      const string count_text=IntegerToString(settings.tick_activity_counter);
      const string period_text=IntegerToString(settings.tick_activity_period);
      Print("Tick Activity Filter ["+count_text+" per "+period_text+
            "s] blocked new signal");
      return SRP_FILTERS_TICK_ACTIVITY;
   }

   return SRP_FILTERS_PASS;
}

#endif

#endif // SRP_CLEAN_ENTRY_FILTERS_MQH
