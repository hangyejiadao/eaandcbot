//+------------------------------------------------------------------+
//| OnTickContinuation.mqh                                           |
//| 模块：隐藏止损管理与 Tick 统计                                             |
//+------------------------------------------------------------------+
/// @file OnTickContinuation.mqh
/// @brief 包含本地隐藏止损/止盈管理及 Tick 活跃度与波动率统计逻辑。
/// @note 无损提取自 SRP_TESTER_SAR_CONTINUATION_MQH。
#ifndef SRP_CLEAN_ONTICK_CONTINUATION_MQH
#define SRP_CLEAN_ONTICK_CONTINUATION_MQH

#ifndef SRP_TESTER_SAR_CONTINUATION_MQH
#define SRP_TESTER_SAR_CONTINUATION_MQH

#ifndef SRP_DYNAMIC_POSITION_PROTECTION_MQH
#define SRP_DYNAMIC_POSITION_PROTECTION_MQH

#ifndef SRP_HIDDEN_STOP_MANAGEMENT_MQH
#define SRP_HIDDEN_STOP_MANAGEMENT_MQH

#include <Trade/Trade.mqh>
#include <Trade/PositionInfo.mqh>

string Srp_HiddenManagementObjectName(const ulong ticket,const string suffix)
{
   return "#ORD_"+IntegerToString((long)ticket,0,32)+"_"+suffix;
}

bool Srp_HiddenReadExistingLevelManaged(const string name,double &level)
{
   const long find_chart=ChartID();
   if(ObjectFind(find_chart,name)<0)
      return false;

   const long read_chart=ChartID();
   level=ObjectGetDouble(read_chart,name,
                         (ENUM_OBJECT_PROPERTY_DOUBLE)9);
   return true;
}

void Srp_PrintHiddenCloseFailureManaged(CPositionInfo *position,
                                        const string chart_symbol,
                                        const int preset_error)
{
   const string prefix=chart_symbol+" Error closing order #";
   const long diagnostic_ticket=(long)position.Ticket();
   const string ticket_text=IntegerToString(diagnostic_ticket,0,32);
   const string message=prefix+ticket_text+": ";
   Print(message,preset_error);
}

void Srp_ManageHiddenStops(CTrade &trade,
                           CPositionInfo *position,
                           const string chart_symbol,
                           const long magic,
                           const bool hidden_stop_loss,
                           const bool hidden_take_profit,
                           const double bid,
                           const double ask)
{
   if(PositionsTotal()<=0)
      return;

   const bool hsl=hidden_stop_loss;
   const bool htp=hidden_take_profit;

   for(int index=0;index<PositionsTotal();index++)
   {

      if(!position.SelectByIndex(index))
         continue;

      const string position_symbol=position.Symbol();
      if(position_symbol!=chart_symbol)
         continue;
      if(position.Magic()!=magic)
         continue;

      const ulong selected_ticket=position.Ticket();

      const string selected_ticket_text=IntegerToString((long)selected_ticket,0,32);
      const double current_sl=position.StopLoss();
      const double current_tp=position.TakeProfit();

      if(hsl && current_sl!=0.0)
      {
         const ulong store_ticket=position.Ticket();
         string suffix="sl";
         Srp_HiddenStoreObjectValue(position_symbol,suffix,store_ticket,
                                    current_sl,0xFF);
      }
      if(htp && current_tp!=0.0)
      {
         const ulong store_ticket=position.Ticket();
         string suffix="tp";
         Srp_HiddenStoreObjectValue(position_symbol,suffix,store_ticket,
                                    current_tp,0x8000);
      }

      const bool has_level_to_migrate=
         (hsl && current_sl!=0.0) || (htp && current_tp!=0.0);
      if(has_level_to_migrate)
      {

         ResetLastError();
         {
            const bool cleared= 
               Srp_HiddenPositionModify(trade,selected_ticket,0.0,0.0);
            if(cleared)
               Print(chart_symbol+"#"+selected_ticket_text+" SL/TP hidden");
            else
            {

               const string error_prefix=chart_symbol+"#"+selected_ticket_text+
                                         " SL/TP hide error: ";
               const int hide_error=GetLastError();
               const string error_text=IntegerToString((long)hide_error,0,32);
               Print(error_prefix+error_text);
            }
         }
      }

      const ENUM_POSITION_TYPE side=position.PositionType();

      if(hsl)
      {
         const string hsl_name=Srp_HiddenManagementObjectName(selected_ticket,"sl");
         double level=0.0;
         if(Srp_HiddenReadExistingLevelManaged(hsl_name,level))
         {
            bool triggered=false;
            if(side==POSITION_TYPE_BUY)
               triggered=(level>=bid);                         
            else if(side==POSITION_TYPE_SELL)
               triggered=(ask>=level);                         

            if(triggered)
            {
               const bool close_result=Srp_PositionClose(trade,selected_ticket);
               if(close_result)
               {
                  Print("Hidden SL closed order");
                  Srp_HiddenDeleteObjects(selected_ticket,hsl,htp);
                  continue;
               }

               const int close_error=GetLastError();
               Srp_PrintHiddenCloseFailureManaged(position,chart_symbol,
                                                   close_error);
            }
         }
      }

      if(htp)
      {
         const string htp_name=Srp_HiddenManagementObjectName(selected_ticket,"tp");
         double level=0.0;
         if(Srp_HiddenReadExistingLevelManaged(htp_name,level))
         {
            bool triggered=false;
            if(side==POSITION_TYPE_BUY)
               triggered=(bid>=level);                         
            else if(side==POSITION_TYPE_SELL)
               triggered=(level>=ask);                         

            if(triggered)
            {
               const bool close_result=Srp_PositionClose(trade,selected_ticket);
               if(close_result)
               {
                  Print("Hidden TP closed order");
                  Srp_HiddenDeleteObjects(selected_ticket,hsl,htp);
                  continue;
               }

               const int close_error=GetLastError();
               Srp_PrintHiddenCloseFailureManaged(position,chart_symbol,
                                                   close_error);
            }
         }
      }

      double request_sl=current_tp;
      double request_tp=current_sl;
      bool read_hsl=false;
      bool read_htp=false;
      if(!hsl)
      {
         const string hsl_name=Srp_HiddenManagementObjectName(selected_ticket,"sl");
         request_sl=ObjectGetDouble(ChartID(),hsl_name,
                                    (ENUM_OBJECT_PROPERTY_DOUBLE)9);
         read_hsl=true;
      }
      if(!htp)
      {
         const string htp_name=Srp_HiddenManagementObjectName(selected_ticket,"tp");
         request_tp=ObjectGetDouble(ChartID(),htp_name,
                                    (ENUM_OBJECT_PROPERTY_DOUBLE)9);
         read_htp=true;
      }

      const bool need_reissue=
         (read_hsl && (request_sl!=0.0 || MathIsValidNumber(request_sl)==false)) ||
         (read_htp && (request_tp!=0.0 || MathIsValidNumber(request_tp)==false));
      if(need_reissue)
      {

         ResetLastError();
         {
            const bool reissue_result=
               Srp_HiddenPositionModify(trade,selected_ticket,
                                        request_sl,request_tp);
            if(reissue_result)
            {

               Print(chart_symbol+"#"+selected_ticket_text+
                     " SL/TP re-activated");

               Srp_HiddenDeleteObjects(selected_ticket,hsl,htp);
            }
            else
            {

               const string error_prefix=chart_symbol+"#"+selected_ticket_text+
                                         " SL/TP reactivate error: ";
               const int reactivate_error=GetLastError();
               const string error_text=IntegerToString((long)reactivate_error,0,32);
               Print(error_prefix+error_text);
            }
         }
      }
   }
}

bool Srp_HiddenPositionModify(CTrade &trade,
                              const ulong ticket,
                              const double sl,
                              const double tp)
{
   return trade.PositionModify(ticket,sl,tp);
}

#endif
#ifndef SRP_TICK_STATISTICS_MQH
#define SRP_TICK_STATISTICS_MQH

enum SrpTickStatisticsLiveResult
{
   SRP_TICK_STATISTICS_LIVE_UPDATED=0,
   SRP_TICK_STATISTICS_LIVE_SKIPPED_TESTER,
   SRP_TICK_STATISTICS_LIVE_RUNTIME_ERROR_PATH,
   SRP_TICK_STATISTICS_LIVE_NONPOSITIVE_PATH_OPEN
};

int Srp_TickStatisticsWrapSub32(const int left,const int right)
{
   return (int)((uint)left-(uint)right);
}

double Srp_TickStatisticsNormalizeWithDigitsManaged(const double value,
                                                     const int digits)
{
   const long whole=Srp_TruncateVolumeUnits64(value);
   if(whole==(long)0x8000000000000000)
      return value;

   const uint unsigned_digits=(uint)digits;
   const int precision=(unsigned_digits<11 ? (int)unsigned_digits : 11);
   const double scales[12]={1.0,10.0,100.0,1000.0,10000.0,100000.0,
                            1000000.0,10000000.0,100000000.0,
                            1000000000.0,10000000000.0,100000000000.0};
   const double scale=scales[precision];
   const double integer_part=(double)whole;
   const double bias=(value>0.0 ? 0.5000001 : -0.5000001);
   const long fraction=Srp_TruncateVolumeUnits64(
      ((value-integer_part)*scale)+bias);
   return (double)fraction/scale+integer_part;
}

SrpTickStatisticsLiveResult Srp_UpdateTickLiveSpreadManaged(
   const int configured_count_96090,
   const double first_price_argument,
   const double second_price_argument,
   double &price_history[],
   double &live_spread_statistic)
{
   if(MQLInfoInteger((ENUM_MQL_INFO_INTEGER)6)!=0)
      return SRP_TICK_STATISTICS_LIVE_SKIPPED_TESTER;

   const int before_shift=Srp_TickStatisticsWrapSub32(
      configured_count_96090,1);
   double shifted_prices[];
   const int ignored_initial_resize=ArrayResize(shifted_prices,before_shift,0);
   const int ignored_shift_copy=ArrayCopy(shifted_prices,price_history,0,1,
                                          before_shift);
   const int ignored_grow=ArrayResize(shifted_prices,
                                      configured_count_96090,0);

   const long last64=(long)configured_count_96090-1;
   if((ulong)last64>=(ulong)(uint)ArraySize(shifted_prices))
   {

      return (SrpTickStatisticsLiveResult)(int)shifted_prices[last64];
   }

   const double normalized_spread=
      Srp_TickStatisticsNormalizeWithDigitsManaged(
         first_price_argument-second_price_argument,_Digits);
   shifted_prices[last64]=normalized_spread;
   const int ignored_commit_copy=ArrayCopy(price_history,shifted_prices,0,0,-1);

   double unused_temporary[];
   double weighted_temporary[];
   int selected_length=configured_count_96090;
   if(selected_length==0)
      selected_length=ArraySize(price_history);

   double output=0.0;

   const int length_delta=Srp_TickStatisticsWrapSub32(
      selected_length,configured_count_96090);
   const bool positive_and_at_most_configured=
      (selected_length>0 && selected_length<=configured_count_96090);
   const bool signed_delta_negative=(length_delta<0);
   if(positive_and_at_most_configured || signed_delta_negative)
   {

      ArrayFree(unused_temporary);
      ArrayFree(weighted_temporary);
      live_spread_statistic=output;
      ArrayFree(shifted_prices);
      ArrayFree(shifted_prices);
      return SRP_TICK_STATISTICS_LIVE_UPDATED;
   }

   const int resize_result=ArrayResize(weighted_temporary,selected_length,0);
   if(resize_result<0)
   {
      ArrayFree(unused_temporary);
      ArrayFree(weighted_temporary);
      live_spread_statistic=output;
      ArrayFree(shifted_prices);
      ArrayFree(shifted_prices);
      return SRP_TICK_STATISTICS_LIVE_UPDATED;
   }

   ArrayFree(unused_temporary);
   ArrayFree(weighted_temporary);
   ArrayFree(shifted_prices);
   ArrayFree(shifted_prices);
   return SRP_TICK_STATISTICS_LIVE_NONPOSITIVE_PATH_OPEN;
}

enum SrpTickStatisticsResult
{
   SRP_TICK_STATISTICS_UPDATED=0,
   SRP_TICK_STATISTICS_RUNTIME_ERROR_PATH,
   SRP_TICK_STATISTICS_LIVE_PATH_OPEN
};

SrpTickStatisticsResult Srp_UpdateTickTemporalStatisticsManaged(
   const int sample_count,
   const uchar window_seconds,
   const double second_price_argument,
   const double point,
   double &price_samples[],
   int &second_samples[],
   double &movement)
{
   double shifted_prices[];
   double shifted_seconds[];

   const int shifted_count=Srp_TickStatisticsWrapSub32(sample_count,1);
   const int ignored_price_resize=ArrayResize(shifted_prices,shifted_count,0);
   const int ignored_time_resize=ArrayResize(shifted_seconds,shifted_count,0);
   const int ignored_price_shift=ArrayCopy(shifted_prices,price_samples,0,1,
                                           shifted_count);
   const int ignored_time_shift=ArrayCopy(shifted_seconds,second_samples,0,1,
                                          shifted_count);
   const int ignored_price_grow=ArrayResize(shifted_prices,sample_count,0);
   const int ignored_time_grow=ArrayResize(shifted_seconds,sample_count,0);

   const long last64=(long)sample_count-1;
   const int last=(int)last64;                                              
   if((ulong)last64>=(ulong)(uint)ArraySize(shifted_prices))
      return (SrpTickStatisticsResult)(int)shifted_prices[last64];
   shifted_prices[last64]=second_price_argument;
   const int now32=(int)(long)TimeCurrent();
   if((ulong)last64>=(ulong)(uint)ArraySize(shifted_seconds))
      return (SrpTickStatisticsResult)(int)shifted_seconds[last64];
   shifted_seconds[last64]=(double)now32;
   const int ignored_price_copy=ArrayCopy(price_samples,shifted_prices,0,0,-1);
   const int ignored_time_copy=ArrayCopy(second_samples,shifted_seconds,0,0,-1);

   if((ulong)last64>=(ulong)(uint)ArraySize(second_samples))
      return (SrpTickStatisticsResult)second_samples[last64];
   if((ulong)last64>=(ulong)(uint)ArraySize(price_samples))
      return (SrpTickStatisticsResult)(int)price_samples[last64];
   const int latest_second=second_samples[last];
   double earlier_price=0.0;
   for(int index=last;index>=0;--index)
   {
      if((uint)index>=(uint)ArraySize(second_samples))
         return (SrpTickStatisticsResult)second_samples[index];

      const int elapsed=(int)((uint)latest_second-(uint)second_samples[index]);
      if(elapsed>(int)window_seconds)
      {
         if((uint)index>=(uint)ArraySize(price_samples))
            return (SrpTickStatisticsResult)(int)price_samples[index];
         earlier_price=price_samples[index];
         break;
      }
   }
   const double difference=price_samples[last]-earlier_price;
   movement=0.0;

   if(point==0.0 || !(difference/point>1000.0))
      movement=difference;

   ArrayFree(shifted_seconds);
   ArrayFree(shifted_prices);
   ArrayFree(shifted_seconds);
   ArrayFree(shifted_prices);
   return SRP_TICK_STATISTICS_UPDATED;
}

void Srp_InitializeTickStatisticsWindowManaged(uchar &window_seconds)
{
   window_seconds=1;                                             
}

void Srp_InitializeTickStatisticsStateManaged(
   bool &count_control,int &sample_count,
   double &live_spread_statistic,double &movement)
{
   count_control=true;                             
   sample_count=0;                                  
   live_spread_statistic=0.0;                              
   movement=0.0;                                    

}

int Srp_SelectTickStatisticsSampleCountManaged(const bool count_control)
{
   return (count_control ? 100 : 0);                         
}

SrpTickStatisticsResult Srp_UpdateTickStatisticsManaged(
   const double first_price_argument,
   const double second_price_argument,
   const double point,
   const int sample_count,const uchar window_seconds,
   double &spread_history[],double &price_samples[],int &second_samples[],
   double &live_spread_statistic,double &movement)
{
   const SrpTickStatisticsLiveResult live_result=
      Srp_UpdateTickLiveSpreadManaged(
         sample_count,first_price_argument,
         second_price_argument,spread_history,live_spread_statistic);
   if(live_result==SRP_TICK_STATISTICS_LIVE_RUNTIME_ERROR_PATH)
      return SRP_TICK_STATISTICS_RUNTIME_ERROR_PATH;
   if(live_result==SRP_TICK_STATISTICS_LIVE_NONPOSITIVE_PATH_OPEN)
      return SRP_TICK_STATISTICS_LIVE_PATH_OPEN;
   return Srp_UpdateTickTemporalStatisticsManaged(
      sample_count,window_seconds,second_price_argument,point,
      price_samples,second_samples,movement);
}

#endif

struct SrpDynamicProtectionScratch
{
   int   field_9bd10;
   ulong field_9bd80;
   uchar field_9bd88;
};

enum SrpDynamicProtectionOutcome
{
   SRP_DYNAMIC_GATE_REJECTED=0,
   SRP_DYNAMIC_FAR_BOUND_UNCHANGED,
   SRP_DYNAMIC_TP_RESELECT_FAILED,
   SRP_DYNAMIC_TICKET_RESELECT_FAILED,
   SRP_DYNAMIC_TRADE_OBJECT_MISSING,
   SRP_DYNAMIC_MODIFY_ATTEMPTED
};

struct SrpDynamicPositionProtectionInputs
{
   bool is_buy_position;
   double bid;
   double ask;
   double point;                                                          
   int offset_points;                                                     
};

struct SrpDynamicProtectionGateInputs
{
   bool is_buy_position;
   double bid;
   double ask;
   double point;
   double digits_value;                                            
   double open_price;
   double sl_gap_value;                                               
   double sl_guard_presence_value;                                                          
   double account_property_0x25;                                         
   double account_property_0x28_ratio;                                 
   double account_property_0x28_gate;                                       
   double volatility_state;                                                   
   bool gate_flag_96084;                                   
   int offset_points;                                      
};

struct SrpDynamicProtectionBound
{
   bool reached;
   double comparison_price;                                                        
};

enum SrpDynamicPositionScanStatus
{
   SRP_DYNAMIC_SCAN_COMPLETE=0,
   SRP_DYNAMIC_SCAN_Step27_RUNTIME_ERROR,
   SRP_DYNAMIC_SCAN_Step27_PATH_OPEN,
   SRP_DYNAMIC_SCAN_POSITION_SELECT_ERROR,
   SRP_DYNAMIC_SCAN_TRADE_OBJECT_ERROR
};

enum SrpDynamicPositionScanErrorSite
{
   SRP_DYNAMIC_SCAN_NO_ERROR=0,
   SRP_DYNAMIC_SCAN_SELECT_VOLUME=1,                 
   SRP_DYNAMIC_SCAN_SELECT_FIRST_OPEN=2,             
   SRP_DYNAMIC_SCAN_SELECT_MIN_OPEN=3,               
   SRP_DYNAMIC_SCAN_SELECT_NEXT_OPEN=4,              
   SRP_DYNAMIC_SCAN_SELECT_MAX_OPEN=5,               
   SRP_DYNAMIC_SCAN_SELECT_TYPE=6,                   
   SRP_DYNAMIC_SCAN_SELECT_ACCOUNT_OPEN=7,                     
   SRP_DYNAMIC_SCAN_SELECT_PRICE_OPEN=8,                       
   SRP_DYNAMIC_SCAN_SELECT_GAP_ONE=9,                          
   SRP_DYNAMIC_SCAN_SELECT_GAP_TWO=10,                         
   SRP_DYNAMIC_SCAN_SELECT_GAP_THREE=11,                       
   SRP_DYNAMIC_SCAN_SELECT_FAR_DIGITS=12,                      
   SRP_DYNAMIC_SCAN_SELECT_TP=13,                              
   SRP_DYNAMIC_SCAN_SELECT_TICKET=14,                          
   SRP_DYNAMIC_SCAN_TRADE_NULL=15                              
};

struct SrpDynamicPositionScanResult
{
   SrpDynamicPositionScanStatus status;
   SrpDynamicPositionScanErrorSite error_site;
   int total_snapshot;
   int matching_position_count;
   double selector10_sum;
   double directional_gap_sum;
   double minimum_open_price;
   double maximum_open_price;
   double step27_movement;
};

double Srp_NormalizeDynamicPriceAtPresetDigits(const double value,
                                                  const double digits_value)
{
   uint digits_index=(uint)digits_value;
   if(digits_index>10)
      digits_index=11;

   const double scale_table[12]={1.0,10.0,100.0,1000.0,10000.0,100000.0,
                                 1000000.0,10000000.0,100000000.0,
                                 1000000000.0,10000000000.0,100000000000.0};
   const double scale=scale_table[digits_index];
   const long whole=Srp_TruncateVolumeUnits64(value);
   if(whole==(long)0x8000000000000000)
      return value;

   const double integer_part=(double)whole;

   const double sign_bias=(value>0.0 ? 0.5000001 : -0.5000001);
   const double rounded_fraction=(double)Srp_TruncateVolumeUnits64(
      ((value-integer_part)*scale)+sign_bias);
   return rounded_fraction/scale+integer_part;
}

bool Srp_DynamicProtectionAccountGateManaged(
   const double ratio,const double property_0x28_gate);

bool Srp_PrepareDynamicProtectionBoundManaged(
   const SrpDynamicProtectionGateInputs &settings,
   SrpDynamicProtectionBound &bound)
{
   bound.reached=false;
   bound.comparison_price=0.0;

   double ratio=0.0;
   if(settings.account_property_0x25!=0.0 ||
      settings.account_property_0x25!=settings.account_property_0x25)
      ratio=settings.account_property_0x28_ratio/
             settings.account_property_0x25;

   if(!Srp_DynamicProtectionAccountGateManaged(
         ratio,settings.account_property_0x28_gate))
      return false;

   const double point_70=70.0*settings.point;
   const double point_60=60.0*settings.point;
   const double offset_delta=(double)settings.offset_points*settings.point;

   if(settings.is_buy_position)
   {

      if(!(settings.volatility_state<(-point_70)))
         return false;
      if(!(settings.bid<settings.open_price-point_60))
         return false;
   }
   else
   {

      if(!(settings.volatility_state>point_70))
         return false;
      if(!(settings.open_price+point_60<settings.ask))
         return false;
   }

   if(settings.sl_guard_presence_value!=0.0 ||
      settings.sl_guard_presence_value!=settings.sl_guard_presence_value)
   {
      const double pad_points=(settings.gate_flag_96084 ? 33.0 : 0.0);
      const double threshold=pad_points*settings.point+
                             offset_delta*150.0;
      if(!(settings.sl_gap_value>threshold))
         return false;
   }

   const double far_offset=offset_delta*(settings.is_buy_position ? -150.0 : 150.0);
   const double quote=(settings.is_buy_position ? settings.bid : settings.ask);
   bound.comparison_price=
      Srp_NormalizeDynamicPriceAtPresetDigits(quote+far_offset,
                                                settings.digits_value);
   bound.reached=true;
   return true;
}

bool Srp_DynamicProtectionAccountGateManaged(
   const double ratio,
   const double property_0x28_gate)
{
   return (property_0x28_gate>0.0 || ratio<0.0);
}

bool Srp_DynamicProtectionStateGateManaged(
   const bool is_buy_position,
   const double movement,
   const double point)
{
   if(is_buy_position)
      return movement<(-70.0*point);
   return movement>(70.0*point);
}

bool Srp_DynamicProtectionOpenPriceGateManaged(
   const bool is_buy_position,
   const double bid,
   const double ask,
   const double open_price,
   const double point)
{
   if(is_buy_position)
      return bid<open_price-(60.0*point);
   return open_price+(60.0*point)<ask;
}

bool Srp_DynamicProtectionGapGateManaged(
   const SrpDynamicProtectionGateInputs &settings)
{
   if(settings.sl_guard_presence_value==0.0 &&
      settings.sl_guard_presence_value==settings.sl_guard_presence_value)
      return true;

   const double pad_points=(settings.gate_flag_96084 ? 33.0 : 0.0);
   const double offset_delta=(double)settings.offset_points*settings.point;
   const double threshold=pad_points*settings.point+offset_delta*150.0;
   return settings.sl_gap_value>threshold;
}

double Srp_DynamicProtectionFarBoundManaged(
   const SrpDynamicProtectionGateInputs &settings)
{
   const double offset_delta=(double)settings.offset_points*settings.point;
   const double far_offset=offset_delta*(settings.is_buy_position ?
                                         -150.0 : 150.0);
   const double quote=(settings.is_buy_position ?
                       settings.bid : settings.ask);
   return Srp_NormalizeDynamicPriceAtPresetDigits(
      quote+far_offset,settings.digits_value);
}

bool Srp_DynamicProtectionRequiresModifyManaged(
   const SrpDynamicProtectionBound &bound,
   const double sl_equality_read)
{
   if(!bound.reached)
      return false;

   if(bound.comparison_price==sl_equality_read &&
      bound.comparison_price==bound.comparison_price &&
      sl_equality_read==sl_equality_read)
      return false;

   return true;
}

double Srp_BuildDynamicPositionStopRuntimeManaged(
   const SrpDynamicProtectionGateInputs &settings)
{
   const double point_offset=(double)settings.offset_points*settings.point;
   const double raw_runtime=(settings.is_buy_position ?
                               settings.bid-point_offset :
                               settings.ask+point_offset);
   return Srp_NormalizeEntryPriceManaged(raw_runtime);
}

double Srp_DynamicPositionProtectionRuntimeManaged(
   const SrpDynamicPositionProtectionInputs &settings)
{
   const double point_offset=(double)settings.offset_points*settings.point;
   if(settings.is_buy_position)
      return Srp_NormalizeEntryPriceManaged(settings.bid-point_offset);
   return Srp_NormalizeEntryPriceManaged(settings.ask+point_offset);
}

SrpDynamicProtectionOutcome Srp_CommitDynamicPositionProtectionManaged(
   CTrade &trade,CPositionInfo *position,
   const bool trade_object_available,
   const SrpDynamicProtectionGateInputs &settings,
   SrpDynamicProtectionScratch &scratch);

SrpDynamicProtectionOutcome Srp_ApplyDynamicPositionProtectionManaged(
   CTrade &trade,
   CPositionInfo *position,
   const bool trade_object_available,
   const SrpDynamicProtectionGateInputs &settings,
   const double sl_equality_read,
   SrpDynamicProtectionScratch &scratch)
{
   SrpDynamicProtectionBound bound;
   if(!Srp_PrepareDynamicProtectionBoundManaged(settings,bound))
      return SRP_DYNAMIC_GATE_REJECTED;

   if(!Srp_DynamicProtectionRequiresModifyManaged(bound,sl_equality_read))
      return SRP_DYNAMIC_FAR_BOUND_UNCHANGED;

   return Srp_CommitDynamicPositionProtectionManaged(
      trade,position,trade_object_available,settings,scratch);
}

SrpDynamicProtectionOutcome Srp_CommitDynamicPositionProtectionManaged(
   CTrade &trade,
   CPositionInfo *position,
   const bool trade_object_available,
   const SrpDynamicProtectionGateInputs &settings,
   SrpDynamicProtectionScratch &scratch)
{

   ResetLastError();
   scratch.field_9bd10=0;
   scratch.field_9bd80=0;
   scratch.field_9bd88=0;

   const double current_tp=position.TakeProfit();

   const double runtime_local=Srp_BuildDynamicPositionStopRuntimeManaged(settings);

   const ulong modify_ticket=position.Ticket();

   if(!trade_object_available)
      return SRP_DYNAMIC_TRADE_OBJECT_MISSING;

   Srp_HiddenPositionModify(trade,modify_ticket,runtime_local,current_tp);
   return SRP_DYNAMIC_MODIFY_ATTEMPTED;
}

SrpDynamicPositionScanStatus Srp_RunDynamicPositionScanManaged(
   CTrade &trade,
   CPositionInfo *position,
   const bool trade_object_available,
   const long expected_magic,
   const double bid,
   const double ask,
   const double point,
   const double digits_value,
   const int offset_points,
   const bool gate_flag_96084,
   const int tick_sample_count,
   const uchar tick_window_seconds,
   double &spread_history[],
   double &price_samples[],
   int &second_samples[],
   double &live_spread_statistic,
   SrpDynamicProtectionScratch &scratch,
   SrpDynamicPositionScanResult &result)
{
   result.status=SRP_DYNAMIC_SCAN_COMPLETE;
   result.error_site=SRP_DYNAMIC_SCAN_NO_ERROR;
   result.total_snapshot=0;
   result.matching_position_count=0;
   result.selector10_sum=0.0;
   result.directional_gap_sum=0.0;
   result.minimum_open_price=0.0;
   result.maximum_open_price=0.0;
   result.step27_movement=0.0;

   const SrpTickStatisticsResult tick_result=

      Srp_UpdateTickStatisticsManaged(ask,bid,point,tick_sample_count,
         tick_window_seconds,spread_history,price_samples,second_samples,
         live_spread_statistic,result.step27_movement);
   if(tick_result==SRP_TICK_STATISTICS_RUNTIME_ERROR_PATH)
   {
      result.status=SRP_DYNAMIC_SCAN_Step27_RUNTIME_ERROR;
      return result.status;
   }
   if(tick_result!=SRP_TICK_STATISTICS_UPDATED)
   {
      result.status=SRP_DYNAMIC_SCAN_Step27_PATH_OPEN;
      return result.status;
   }

   const int total=PositionsTotal();
   result.total_snapshot=total;
   if(total<=0)
      return result.status;

   double selector10_sum=0.0;
   double directional_gap_sum=0.0;
   double min_open=0.0;
   double max_open=0.0;
   int matching_count=0;

   for(int index=0;index<total;++index)
   {
      const ulong indexed_ticket=PositionGetTicket(index);
      if(!PositionSelectByTicket(indexed_ticket))
         continue;

      if(PositionGetString((ENUM_POSITION_PROPERTY_STRING)0)!=_Symbol)
         continue;
      if(PositionGetInteger((ENUM_POSITION_PROPERTY_INTEGER)12)!=
         expected_magic)
         continue;

      selector10_sum+=position.Profit();
      result.selector10_sum=selector10_sum;

      const double first_open=position.PriceOpen();
      if((min_open==0.0 && min_open==min_open) || min_open>first_open)
      {
         min_open=position.PriceOpen();
         result.minimum_open_price=min_open;
      }

      const double next_open=position.PriceOpen();
      if(next_open>max_open)
      {
         max_open=position.PriceOpen();
         result.maximum_open_price=max_open;
      }

      ++matching_count;
      result.matching_position_count=matching_count;
      const long position_type=(long)position.PositionType();
      if(position_type!=0 && position_type!=1)
         continue;

      const bool is_buy=(position_type==0);

      const double account_open=position.PriceOpen();
      directional_gap_sum+=(is_buy ? bid-account_open : account_open-ask);
      result.directional_gap_sum=directional_gap_sum;

      const double account_property_0x25=AccountInfoDouble(
         (ENUM_ACCOUNT_INFO_DOUBLE)0x25);
      double ratio=0.0;
      if(account_property_0x25!=0.0 ||
         account_property_0x25!=account_property_0x25)
      {
         const double ratio_numerator=AccountInfoDouble(
            (ENUM_ACCOUNT_INFO_DOUBLE)0x28);
         ratio=ratio_numerator/account_property_0x25;
      }
      const double account_property_0x28_gate=AccountInfoDouble(
         (ENUM_ACCOUNT_INFO_DOUBLE)0x28);
      if(!Srp_DynamicProtectionAccountGateManaged(
            ratio,account_property_0x28_gate))
         continue;

      if(!Srp_DynamicProtectionStateGateManaged(
            is_buy,result.step27_movement,point))
         continue;

      const double price_gate_open=position.PriceOpen();
      if(!Srp_DynamicProtectionOpenPriceGateManaged(
            is_buy,bid,ask,price_gate_open,point))
         continue;

      const double sl_first=position.StopLoss();
      const double sl_gap=(is_buy ? bid-sl_first : sl_first-ask);

      const double sl_guard_presence=position.StopLoss();

      SrpDynamicProtectionGateInputs settings;
      settings.is_buy_position=is_buy;
      settings.bid=bid;
      settings.ask=ask;
      settings.point=point;
      settings.digits_value=digits_value;
      settings.open_price=price_gate_open;
      settings.sl_gap_value=sl_gap;
      settings.sl_guard_presence_value=sl_guard_presence;
      settings.account_property_0x25=account_property_0x25;
      settings.account_property_0x28_ratio=ratio;
      settings.account_property_0x28_gate=account_property_0x28_gate;
      settings.volatility_state=result.step27_movement;
      settings.gate_flag_96084=gate_flag_96084;
      settings.offset_points=offset_points;
      if(!Srp_DynamicProtectionGapGateManaged(settings))
         continue;

      SrpDynamicProtectionBound bound;
      bound.reached=true;
      bound.comparison_price=Srp_DynamicProtectionFarBoundManaged(settings);
      const double sl_equality_read=position.StopLoss();
      if(!Srp_DynamicProtectionRequiresModifyManaged(
            bound,sl_equality_read))
         continue;

      const SrpDynamicProtectionOutcome modify_result=
         Srp_CommitDynamicPositionProtectionManaged(
            trade,position,trade_object_available,settings,scratch);
      if(modify_result==SRP_DYNAMIC_TP_RESELECT_FAILED)
      {
         result.status=SRP_DYNAMIC_SCAN_POSITION_SELECT_ERROR;
         result.error_site=SRP_DYNAMIC_SCAN_SELECT_TP;
         return result.status;
      }
      if(modify_result==SRP_DYNAMIC_TICKET_RESELECT_FAILED)
      {
         result.status=SRP_DYNAMIC_SCAN_POSITION_SELECT_ERROR;
         result.error_site=SRP_DYNAMIC_SCAN_SELECT_TICKET;
         return result.status;
      }
      if(modify_result==SRP_DYNAMIC_TRADE_OBJECT_MISSING)
      {
         result.status=SRP_DYNAMIC_SCAN_TRADE_OBJECT_ERROR;
         result.error_site=SRP_DYNAMIC_SCAN_TRADE_NULL;
         return result.status;
      }
   }

   return result.status;
}

#endif

enum SrpTesterSarContinuationStatus
{
   SRP_TESTER_SAR_POST_SCAN_CONTINUATION_REQUIRED=0,
   SRP_TESTER_SAR_ACCOUNT_ORDER_CAPACITY_EXIT,
   SRP_TESTER_SAR_ARRAY_RUNTIME_ERROR_PATH,
   SRP_TESTER_SAR_DYNAMIC_SCAN_ERROR
};

struct SrpTesterSarContinuationResult
{
   SrpTesterSarContinuationStatus status;
   int next_initial_route;
   int sample_count;
   int resized_spread_history_count;
   int account_limit_orders_value;
   int orders_total_snapshot;
   double spread_statistic;
   SrpDynamicPositionScanStatus dynamic_scan_status;
   SrpDynamicPositionScanErrorSite dynamic_scan_error_site;
};

SrpTesterSarContinuationStatus Srp_RunTesterSarContinuationManaged(
   CTrade &trade,
   CPositionInfo *position,
   const bool trade_object_available,
   const long expected_magic,
   const MqlTick &tick,
   const double point,
   const int digits,
   const int threshold_96164,
   int &state_96080,
   int &state_9607c,
   uchar &flag_96084,
   const bool array_control_96094,
   int &sample_count_96090,
   const uchar window_seconds_96078,
   double &spread_history_960b0[],
   double &price_samples_960f0[],
   int &second_samples_96130[],
   double &live_spread_96088,
   SrpDynamicProtectionScratch &dynamic_scratch,
   SrpDynamicPositionScanResult &dynamic_result,
   SrpTesterSarContinuationResult &out)
{
   out.status=SRP_TESTER_SAR_POST_SCAN_CONTINUATION_REQUIRED;
   out.next_initial_route=0x75CC1;
   out.sample_count=0;
   out.resized_spread_history_count=0;
   out.account_limit_orders_value=0;
   out.orders_total_snapshot=0;
   out.spread_statistic=0.0;
   out.dynamic_scan_status=SRP_DYNAMIC_SCAN_COMPLETE;
   out.dynamic_scan_error_site=SRP_DYNAMIC_SCAN_NO_ERROR;

   if(state_96080<=threshold_96164)
      state_96080=(int)((uint)threshold_96164+1u);
   if(state_9607c<=threshold_96164)
      state_9607c=(int)((uint)threshold_96164+1u);
   flag_96084=1;
   if(state_96080<=32)
      state_96080=33;

   out.account_limit_orders_value=(int)AccountInfoInteger(
      (ENUM_ACCOUNT_INFO_INTEGER)47);
   if(out.account_limit_orders_value!=0)
   {
      out.orders_total_snapshot=OrdersTotal();
      if(out.orders_total_snapshot>=out.account_limit_orders_value)
      {
         out.status=SRP_TESTER_SAR_ACCOUNT_ORDER_CAPACITY_EXIT;
         out.next_initial_route=0x72BC9;
         return out.status;
      }
   }

   live_spread_96088=Srp_TickStatisticsNormalizeWithDigitsManaged(
      tick.ask-tick.bid,digits);
   out.spread_statistic=live_spread_96088;
   sample_count_96090=(array_control_96094 ? 100 : 0);
   out.sample_count=sample_count_96090;

   out.resized_spread_history_count=ArrayResize(
      spread_history_960b0,sample_count_96090,0);
   ArrayResize(price_samples_960f0,sample_count_96090,0);
   ArrayResize(second_samples_96130,sample_count_96090,0);

   const int spread_history_length=ArraySize(spread_history_960b0);
   if((uint)sample_count_96090>(uint)spread_history_length)
   {
      out.status=SRP_TESTER_SAR_ARRAY_RUNTIME_ERROR_PATH;
      out.next_initial_route=0x75B87;
      return out.status;
   }

   for(int i=0;i<sample_count_96090;++i)
      spread_history_960b0[i]=live_spread_96088;

   out.dynamic_scan_status=Srp_RunDynamicPositionScanManaged(
      trade,position,trade_object_available,expected_magic,tick.bid,tick.ask,point,
      (double)digits,state_96080,flag_96084!=0,
      sample_count_96090,window_seconds_96078,
      spread_history_960b0,price_samples_960f0,second_samples_96130,
      live_spread_96088,dynamic_scratch,dynamic_result);
   out.dynamic_scan_error_site=dynamic_result.error_site;
   if(out.dynamic_scan_status!=SRP_DYNAMIC_SCAN_COMPLETE)
   {
      out.status=SRP_TESTER_SAR_DYNAMIC_SCAN_ERROR;
      out.next_initial_route=0x75CC1;
      return out.status;
   }

   return out.status;
}

#endif

#endif // SRP_CLEAN_ONTICK_CONTINUATION_MQH
