//+------------------------------------------------------------------+
//| LiveNonSarRoute.mqh                                              |
//| 模块：实时非 SAR 路由、初始保护与移动止损                                        |
//+------------------------------------------------------------------+
/// @file LiveNonSarRoute.mqh
/// @brief 负责实盘/回测非 SAR 分支、即时轨道选择、隐藏对象扫描、初始止损止盈与移动止损。
/// @note 无损提取自 SRP_LIVE_NON_SAR_CONTINUATION_MQH。
#ifndef SRP_CLEAN_LIVE_NON_SAR_ROUTE_MQH
#define SRP_CLEAN_LIVE_NON_SAR_ROUTE_MQH

#ifndef SRP_LIVE_NON_SAR_CONTINUATION_MQH
#define SRP_LIVE_NON_SAR_CONTINUATION_MQH

#ifndef SRP_LIVE_BANDS_ROUTE_MQH
#define SRP_LIVE_BANDS_ROUTE_MQH

#ifndef SRP_ONTICK_FIRST_POSITION_PASS_MQH
#define SRP_ONTICK_FIRST_POSITION_PASS_MQH

#include <Trade/Trade.mqh>
#ifndef SRP_ONTICK_HIDDEN_OBJECT_SWEEP_MQH
#define SRP_ONTICK_HIDDEN_OBJECT_SWEEP_MQH

struct SrpOnTickHiddenObjectSweepResult
{
   bool complete;
   int objects_total;
   int names_read;
   int matching_names;
   int ticket_conversions;
   int position_ticket_matches;
   int delete_calls;
   int failed_index;
};

void Srp_ResetOnTickHiddenObjectSweepResult(
   SrpOnTickHiddenObjectSweepResult &result)
{
   result.complete=false;
   result.objects_total=0;
   result.names_read=0;
   result.matching_names=0;
   result.ticket_conversions=0;
   result.position_ticket_matches=0;
   result.delete_calls=0;
   result.failed_index=-1;
}

bool Srp_ReadOnTickHiddenPositionObjectManaged(
   const ulong ticket,const string suffix,int &find_result,double &price)
{
   string key_suffix=suffix;
   const string name=Srp_HiddenManagementObjectName(ticket,key_suffix);
   const long chart_id=ChartID();
   find_result=ObjectFind(chart_id,name);
   if(find_result<0)
   {
      price=0.0;
      return false;
   }

   price=ObjectGetDouble(chart_id,name,
                         (ENUM_OBJECT_PROPERTY_DOUBLE)9);
   return true;
}

bool Srp_RunOnTickHiddenObjectSweepManaged(
   SrpOnTickHiddenObjectSweepResult &result)
{
   Srp_ResetOnTickHiddenObjectSweepResult(result);

   const long chart_id=ChartID();
   const int total=ObjectsTotal(chart_id,-1,-1);
   result.objects_total=total;

   for(int index=total-1;index>=0;index--)
   {
      const string name=ObjectName(chart_id,index,-1,-1);
      result.names_read++;
      if(name=="")
         result.failed_index=index;                                           

      const bool marker_match=(StringFind(name,"#ORD",0)>=0);
      if(!marker_match)
         continue;

      result.matching_names++;
      const string label=ObjectGetString(chart_id,name,
                                          (ENUM_OBJECT_PROPERTY_STRING)6);
      const long converted=(long)StringToInteger(label);
      result.ticket_conversions++;
      if(PositionSelectByTicket((ulong)converted))
      {
         result.position_ticket_matches++;
         continue;
      }

      ObjectDelete(chart_id,name);
      result.delete_calls++;
   }

   result.complete=true;
   return true;
}

#endif
#ifndef SRP_INITIAL_PROTECTION_MANAGEMENT_MQH
#define SRP_INITIAL_PROTECTION_MANAGEMENT_MQH

#include <Trade/Trade.mqh>
#include <Trade/PositionInfo.mqh>

int Srp_MultiplyInt32Wrap(const int left,const int right)
{
   const uint bits=(uint)left*(uint)right;
   return (int)bits;
}

enum ENUM_SRP_INITIAL_PROTECTION_OUTCOME
{
   SRP_INITIAL_PROTECTION_READY=0,
   SRP_INITIAL_PROTECTION_STOPLEVEL_SL_MESSAGE=1,
   SRP_INITIAL_PROTECTION_STOPLEVEL_TP_MESSAGE=2
};

ENUM_SRP_INITIAL_PROTECTION_OUTCOME Srp_ManageInitialProtectionManaged(
   CTrade &trade,
   CPositionInfo *position,
   const string chart_symbol,
   const long magic,
   long &day_scoped_state,
   const bool hidden_stop_loss,
   const bool hidden_take_profit,
   const int stop_loss_points,
   const int take_profit_points,
   const int direction_multiplier,
   const int stop_threshold_T,
   const double average_open_price,
   const MqlTick &tick,
   const double point,
   double &runtime_sl_out,
   double &runtime_tp_out)
{
   double runtime_sl=0.0;
   if(stop_loss_points>0)
   {
      const int signed_sl_points=
         Srp_MultiplyInt32Wrap(stop_loss_points,direction_multiplier);
      const double raw_sl=average_open_price-
                          point*(double)signed_sl_points;
      runtime_sl=Srp_NormalizeEntryPriceManaged(raw_sl);
   }

   double runtime_tp=0.0;
   if(take_profit_points>0)
   {
      const int signed_tp_points=
         Srp_MultiplyInt32Wrap(take_profit_points,direction_multiplier);
      const double raw_tp=average_open_price+
                          point*(double)signed_tp_points;
      runtime_tp=Srp_NormalizeEntryPriceManaged(raw_tp);
   }
   runtime_sl_out=runtime_sl;
   runtime_tp_out=runtime_tp;

   if(!hidden_stop_loss && stop_loss_points!=0 &&
      stop_loss_points<=stop_threshold_T)
   {
      Print(" StopLoss have to be greater than STOPLEVEL");
      return SRP_INITIAL_PROTECTION_STOPLEVEL_SL_MESSAGE;
   }
   if(!hidden_take_profit && take_profit_points!=0 &&
      take_profit_points<=stop_threshold_T)
   {
      Print("TakeProfit have to be greater than STOPLEVEL");
      return SRP_INITIAL_PROTECTION_STOPLEVEL_TP_MESSAGE;
   }

   const int last_index=PositionsTotal()-1;
   for(int index=last_index;index>=0;--index)
   {
      if(!position.SelectByIndex(index))
         continue;

      if(position.Magic()!=magic)
         continue;
      const string position_symbol=position.Symbol();
      if(position_symbol!=chart_symbol)
         continue;

      const double current_tp=position.TakeProfit();
      const double current_sl=position.StopLoss();
      const ENUM_POSITION_TYPE side=
         (ENUM_POSITION_TYPE)position.PositionType();
      const string gate_symbol=position.Symbol();
      if(!Srp_HiddenTesterDistanceGate(gate_symbol,side,current_sl,current_tp,
                                       stop_threshold_T))
         continue;

      if(runtime_sl!=0.0 || runtime_sl!=runtime_sl)
      {
         if(hidden_stop_loss)
         {
            const ulong object_ticket=
               position.Ticket();
            string suffix="sl";
            Srp_HiddenStoreObjectValue(chart_symbol,suffix,object_ticket,
                                       runtime_sl,0xFF);

            const ulong printed_ticket=position.Ticket();
            const string ticket_text=IntegerToString((long)printed_ticket,0,32);
            const string level_text=DoubleToString(runtime_sl,_Digits);
            Print(" #"+ticket_text+" update SL :"+level_text);
         }
         else
         {

            ResetLastError();
            const double request_tp=position.TakeProfit();
            const ulong modify_ticket=
               position.Ticket();
            Srp_HiddenPositionModify(trade,modify_ticket,runtime_sl,
                                     request_tp);
         }
      }

      if(runtime_tp!=0.0 || runtime_tp!=runtime_tp)
      {

         position.SelectByIndex(index);
         if(hidden_take_profit)
         {
            const ulong object_ticket=
               position.Ticket();
            string suffix="tp";
            Srp_HiddenStoreObjectValue(chart_symbol,suffix,object_ticket,
                                       runtime_tp,0x8000);

            const ulong printed_ticket=position.Ticket();
            const string ticket_text=IntegerToString((long)printed_ticket,0,32);
            const string level_text=DoubleToString(runtime_tp,_Digits);
            Print(" #"+ticket_text+" update TP :"+level_text);
         }
         else
         {

            ResetLastError();

            const double request_sl=position.StopLoss();
            const ulong modify_ticket=
               position.Ticket();
            Srp_HiddenPositionModify(trade,modify_ticket,request_sl,
                                     runtime_tp);
         }
      }
   }
   return SRP_INITIAL_PROTECTION_READY;
}

#endif
#ifndef SRP_TRAILING_MANAGEMENT_MQH
#define SRP_TRAILING_MANAGEMENT_MQH

#include <Trade/Trade.mqh>
#include <Trade/PositionInfo.mqh>

string Srp_TrailingBaselineObjectName(const ulong ticket)
{

   return "#ORD_"+IntegerToString((long)ticket,0,32)+"_sl";
}

bool Srp_TrailingIsUnordered(const double left,const double right)
{

   return (left!=left || right!=right);
}

// Adjust trailing stops for positions managed by this expert.
void Srp_ManageTrailingPositionsManaged(
   CTrade &trade,
   CPositionInfo *position,
   const string chart_symbol,
   const long magic,
   const bool hidden_stop_loss,
   const int activation_points,
   const int distance_points,
   const int step_points,
   const int stop_threshold_T,
   const double average_open_price,
   const MqlTick &tick,
   const double point)
{
   if(activation_points==0)
      return;
   if(distance_points<=stop_threshold_T)
   {

      Print("TrailSL has to be greater than stoplevel");
      return;
   }

   const double activation_delta=(double)activation_points*point;
   const double distance_delta=(double)distance_points*point;
   const double step_delta=(double)step_points*point;
   const double threshold_gap=(double)stop_threshold_T*point;

   const int last_index=PositionsTotal()-1;
   for(int index=last_index;index>=0;--index)
   {
      if(!position.SelectByIndex(index))
         continue;

      if(position.Magic()!=magic)
         continue;
      const string position_symbol=position.Symbol();
      if(position_symbol!=chart_symbol)
         continue;

      const double current_tp=position.TakeProfit();
      const double current_sl=position.StopLoss();
      const ENUM_POSITION_TYPE first_side=
         (ENUM_POSITION_TYPE)position.PositionType();
      const string gate_symbol=position.Symbol();
      if(!Srp_HiddenTesterDistanceGate(gate_symbol,first_side,current_sl,
                                       current_tp,stop_threshold_T))
         continue;

      const double current_sl_after_gate=position.StopLoss();
      double baseline_B;
      if(hidden_stop_loss)
      {
         const ulong object_ticket=
            position.Ticket();
         const string baseline_name=
            Srp_TrailingBaselineObjectName(object_ticket);
         baseline_B=ObjectGetDouble(ChartID(),baseline_name,
                                    (ENUM_OBJECT_PROPERTY_DOUBLE)9);
      }
      else
      {

         baseline_B=current_sl_after_gate;
      }

      const ENUM_POSITION_TYPE side=
         (ENUM_POSITION_TYPE)position.PositionType();

      double runtime_local=0.0;
      double favorable_move=0.0;
      bool buy_active=false;
      if(side==POSITION_TYPE_BUY)
      {
         favorable_move=Srp_NormalizeFilterValue(tick.bid-average_open_price,
                                                  chart_symbol);
         buy_active=(favorable_move>=activation_delta);
      }
      if(buy_active)
      {

         runtime_local=Srp_NormalizeEntryPriceManaged(tick.bid-distance_delta);
         const double step_floor=baseline_B+step_delta;

         if(runtime_local<step_floor
            || Srp_TrailingIsUnordered(runtime_local,step_floor))
            continue;

         const double gap=tick.bid-runtime_local;

         if(!(gap>threshold_gap))
            continue;
      }

      else if((ENUM_POSITION_TYPE)position.PositionType()==POSITION_TYPE_SELL)
      {
         favorable_move=Srp_NormalizeFilterValue(average_open_price-tick.ask,
                                                  chart_symbol);
         if(!(favorable_move>=activation_delta))
            continue;

         runtime_local=Srp_NormalizeEntryPriceManaged(tick.ask+distance_delta);
         if(baseline_B!=0.0)
         {
            const double step_ceiling=baseline_B-step_delta;

            if(step_ceiling<runtime_local
               || Srp_TrailingIsUnordered(step_ceiling,runtime_local))
               continue;
         }

         const double gap=runtime_local-tick.ask;
         if(!(gap>threshold_gap))
            continue;
      }
      else
      {
         continue;
      }

      const double rounded_change=Srp_NormalizeFilterValue(
         baseline_B-runtime_local,chart_symbol);
      if(rounded_change==0.0 && !Srp_TrailingIsUnordered(rounded_change,0.0))
         continue;

      if(hidden_stop_loss)
      {
         const ulong store_ticket=
            position.Ticket();
         string suffix="sl";
         Srp_HiddenStoreObjectValue(position_symbol,suffix,store_ticket,
                                    runtime_local,0xFF);

         const string ticket_text=IntegerToString((long)store_ticket,0,32);
         Print(position_symbol+" #"+ticket_text+" hidden Trail");
         continue;
      }

      ResetLastError();
      const double request_tp=position.TakeProfit();
      const ulong modify_ticket=position.Ticket();
      if(!Srp_HiddenPositionModify(trade,modify_ticket,runtime_local,request_tp))
         Print(" OrderModify Trailing error ",GetLastError());
   }
}

#endif

enum SrpFirstPositionPassStatus
{
   SRP_FIRST_POSITION_PASS_TRAILING_COMPLETE=0,
   SRP_FIRST_POSITION_PASS_HIDDEN_OBJECT_LOOKUP_OPEN,
   SRP_FIRST_POSITION_PASS_HIDDEN_OBJECT_SWEEP_OPEN,
   SRP_FIRST_POSITION_PASS_INITIAL_GATE_STATE_OPEN,

   SRP_FIRST_POSITION_PASS_POSITION_SELECT_ERROR,
   SRP_FIRST_POSITION_PASS_TRAILING_CONTEXT_OPEN
};

struct SrpFirstPositionPassResult
{
   SrpFirstPositionPassStatus status;
   int failed_route;
   int total_snapshot;
   double selector10_sum;
   double directional_gap_sum;
   double minimum_open_price;
   double maximum_positive_open_price;
   int direction_multiplier;
   bool initial_protection_was_run;
   ENUM_SRP_INITIAL_PROTECTION_OUTCOME initial_protection_outcome;
   double initial_runtime_sl;
   double initial_runtime_tp;
   int hidden_sl_object_find;
   double hidden_sl_object_price;
   int hidden_tp_object_find;
   double hidden_tp_object_price;
   bool missing_level_flag_r12;
   SrpOnTickHiddenObjectSweepResult hidden_sweep;
   SrpPositionEntryCollector entry_context;
};

void Srp_ResetFirstPositionPassResult(SrpFirstPositionPassResult &result)
{
   result.status=SRP_FIRST_POSITION_PASS_POSITION_SELECT_ERROR;
   result.failed_route=0;
   result.total_snapshot=0;
   result.selector10_sum=0.0;
   result.directional_gap_sum=0.0;
   result.minimum_open_price=0.0;
   result.maximum_positive_open_price=0.0;
   result.direction_multiplier=0;
   result.initial_protection_was_run=false;
   result.initial_protection_outcome=SRP_INITIAL_PROTECTION_READY;
   result.initial_runtime_sl=0.0;
   result.initial_runtime_tp=0.0;
   result.hidden_sl_object_find=-1;
   result.hidden_sl_object_price=0.0;
   result.hidden_tp_object_find=-1;
   result.hidden_tp_object_price=0.0;
   result.missing_level_flag_r12=false;
   Srp_ResetOnTickHiddenObjectSweepResult(result.hidden_sweep);
   Srp_ResetPositionEntryCollector(result.entry_context);
}

SrpFirstPositionPassStatus Srp_RunOnTickFirstPositionPassManaged(
   CTrade &trade,
   CPositionInfo *position,
   const string chart_symbol,
   const long magic,
   const bool hidden_stop_loss,
   const bool hidden_take_profit,
   const int stop_loss_points,
   const int take_profit_points,
   const int trailing_activation_points,
   const int trailing_distance_points,
   const int trailing_step_points,
   const int stop_threshold_T,
   const MqlTick &tick,
   const double point,
   long &day_scoped_state,
   SrpFirstPositionPassResult &result)
{
   Srp_ResetFirstPositionPassResult(result);

   if(hidden_stop_loss || hidden_take_profit)
      Srp_ManageHiddenStops(trade,position,chart_symbol,magic,hidden_stop_loss,
                            hidden_take_profit,tick.bid,tick.ask);

   result.total_snapshot=PositionsTotal();
   bool missing_protection_level=false;                                          
   double largest_position_volume=0.0;                                     
   for(int index=0;index<result.total_snapshot;index++)
   {
      const ulong ticket=PositionGetTicket(index);           

      if(!PositionSelectByTicket(ticket))
         continue;

      if(PositionGetString(POSITION_SYMBOL)!=chart_symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC)!=magic)
         continue;

      result.selector10_sum+=position.Profit();

      const double first_open=position.PriceOpen();
      if(result.minimum_open_price==0.0 ||
         (result.minimum_open_price>first_open))
      {
         result.minimum_open_price=position.PriceOpen();
      }

      const double positive_check_open=position.PriceOpen();

      if(positive_check_open>result.maximum_positive_open_price)
      {
         result.maximum_positive_open_price=position.PriceOpen();
      }

      const ENUM_POSITION_TYPE side=
         position.PositionType();

      if(side==POSITION_TYPE_BUY)
      {
         const double side_open=position.PriceOpen();
         result.directional_gap_sum+=tick.bid-side_open;

         const double runtime_volume=position.Volume();

         if(runtime_volume>largest_position_volume)
         {
            result.direction_multiplier=1;
            largest_position_volume=position.Volume();
         }
         else
            result.direction_multiplier=1;
      }
      else if(side==POSITION_TYPE_SELL)
      {
         const double side_open=position.PriceOpen();
         result.directional_gap_sum+=side_open-tick.ask;

         const double runtime_volume=position.Volume();
         if(runtime_volume>largest_position_volume)
         {
            result.direction_multiplier=-1;
            largest_position_volume=position.Volume();
         }
         else
            result.direction_multiplier=-1;                         
      }

      SrpPositionEntryRuntimeTerms terms;
      Srp_ReadCurrentPositionRuntimeTermsManaged(
         position,result.entry_context,terms);

      if(stop_loss_points!=0)
      {
         const ulong hidden_sl_ticket=position.Ticket();
         const double current_sl=position.StopLoss();
         double effective_sl=current_sl;
         if(hidden_stop_loss)
         {
            const bool found=Srp_ReadOnTickHiddenPositionObjectManaged(
               hidden_sl_ticket,"sl",result.hidden_sl_object_find,
               result.hidden_sl_object_price);
            if(!found)
               result.hidden_sl_object_price=current_sl;
            else
               effective_sl=result.hidden_sl_object_price;
         }

         if(0.0>=effective_sl)
            missing_protection_level=true;
      }

      if(take_profit_points!=0)
      {
         const ulong hidden_tp_ticket=position.Ticket();
         const double current_tp=position.TakeProfit();
         double effective_tp=current_tp;
         if(hidden_take_profit)
         {
            const bool found=Srp_ReadOnTickHiddenPositionObjectManaged(
               hidden_tp_ticket,"tp",result.hidden_tp_object_find,
               result.hidden_tp_object_price);
            if(!found)
               result.hidden_tp_object_price=current_tp;
            else
               effective_tp=result.hidden_tp_object_price;
         }

         if(0.0>=effective_tp)
            missing_protection_level=true;
      }

      Srp_CommitCurrentPositionRuntimeManaged(result.entry_context,terms);
   }

   if(hidden_stop_loss || hidden_take_profit)
   {
      if(!Srp_RunOnTickHiddenObjectSweepManaged(result.hidden_sweep))
      {
         result.status=SRP_FIRST_POSITION_PASS_HIDDEN_OBJECT_SWEEP_OPEN;
         result.failed_route=0x70C64;
         return result.status;
      }
   }
   result.missing_level_flag_r12=missing_protection_level;

   result.entry_context.largest_position_volume=largest_position_volume;
   const double average_open_price=
      Srp_FinalizeInitialPositionRuntimeManaged(result.entry_context);
   const bool run_initial_protection=
      missing_protection_level;
   if(run_initial_protection)
   {
      result.initial_protection_was_run=true;
      result.initial_protection_outcome=Srp_ManageInitialProtectionManaged(
         trade,position,chart_symbol,magic,day_scoped_state,
         hidden_stop_loss,hidden_take_profit,
         stop_loss_points,take_profit_points,result.direction_multiplier,
         stop_threshold_T,average_open_price,tick,point,
         result.initial_runtime_sl,result.initial_runtime_tp);
   }

   Srp_ManageTrailingPositionsManaged(
      trade,position,chart_symbol,magic,hidden_stop_loss,trailing_activation_points,
      trailing_distance_points,trailing_step_points,stop_threshold_T,
      average_open_price,tick,point);

   result.status=SRP_FIRST_POSITION_PASS_TRAILING_COMPLETE;
   result.failed_route=0;
   return result.status;
}

#endif
#ifndef SRP_IMMEDIATE_BAND_ROUTE_MQH
#define SRP_IMMEDIATE_BAND_ROUTE_MQH

#ifndef SRP_BAND_Step45_MQH
#define SRP_BAND_Step45_MQH

long Srp_ReadStep45SeriesField6Managed(const string series_symbol_9bd28)
{
   long field_values[1];
   const int copied=CopyTickVolume(series_symbol_9bd28,PERIOD_CURRENT,0,1,
                                   field_values);
   if(copied<=0)
      return (long)-1;
   return field_values[0];
}

#endif

enum SrpImmediateBandRouteResult
{
   SRP_IMMEDIATE_BAND_FILTER_BLOCKED=0,
   SRP_IMMEDIATE_BAND_FILTER_SPECIAL_ERROR,
   SRP_IMMEDIATE_BAND_SIGNAL_GATE_BLOCKED,
   SRP_IMMEDIATE_BAND_VOLATILITY_ARMED,
   SRP_IMMEDIATE_BAND_ENTRY_PATH_CALLED
};

enum SrpImmediateBandSelectionResult
{
   SRP_BAND_SELECTION_NOT_SELECTED=0,
   SRP_BAND_SELECTION_PENDING_ROUTE,
   SRP_BAND_SELECTION_LOWER_BAND_REQUIRED,
   SRP_BAND_SELECTION_SELL_UPPER_REQUIRED,
   SRP_BAND_SELECTION_BUY_Step45_REQUIRED,
   SRP_BAND_SELECTION_SELL_Step45_REQUIRED,
   SRP_BAND_SELECTION_OUTER_TICK_BLOCKED,
   SRP_BAND_SELECTION_BUY_READY,
   SRP_BAND_SELECTION_SELL_READY,
   SRP_BAND_SELECTION_SIDE_GATES_BLOCKED
};

struct SrpImmediateBandSelectionInputs
{
   bool  global_tick_block;                                                
   int   event_flags;                                           
   bool  volatility_filter_enabled;                  
   int   pending_signal;                             
   int   current_side_count;                                             
   int   current_bar_count;                                                   
   int   last_processed_time;                        

   double point;                                                       
   double band_gate_scalar;                                       
   double buy_limit_scalar;                                       
   double sell_limit_scalar;                                      
   double buy_runtime;                                    
   double sell_runtime;                                   
   double buy_gate_reference;                                                    
   double sell_gate_reference;                                       

   int   maximum_orders;                              
   uchar direction_mask;                                    
   int   branch_mode;                           
   int   global_side_mode;                            
};

struct SrpImmediateBandSelection
{
   bool buy;
   int  side_adjusted_count;
   bool writes_last_processed_state;
};

SrpImmediateBandSelectionResult Srp_SelectImmediateBandSideManaged(
   const SrpImmediateBandSelectionInputs &settings,
   SrpImmediateBandSelection &selection)
{
   selection.buy=false;
   selection.side_adjusted_count=settings.current_side_count;
   selection.writes_last_processed_state=false;

   if(settings.global_tick_block || ((settings.event_flags&1)!=0))
   {
      selection.writes_last_processed_state=true;
      return SRP_BAND_SELECTION_OUTER_TICK_BLOCKED;
   }

   if(settings.volatility_filter_enabled
      && settings.current_side_count==0
      && settings.pending_signal!=0)
      return SRP_BAND_SELECTION_PENDING_ROUTE;

   return SRP_BAND_SELECTION_LOWER_BAND_REQUIRED;
}

SrpImmediateBandSelectionResult Srp_ContinueImmediateBandAfterLowerBandManaged(
   const SrpImmediateBandSelectionInputs &settings,
   const double low_handle_buffer2,
   SrpImmediateBandSelection &selection)
{
   selection.buy=false;
   selection.side_adjusted_count=settings.current_side_count;
   selection.writes_last_processed_state=false;
   const double band_gate=settings.point*settings.band_gate_scalar;
   const double low_minus_gate=low_handle_buffer2-band_gate;
   const bool select_sell_path=
      (!(low_minus_gate>settings.buy_runtime))
      || (settings.last_processed_time==settings.current_bar_count);
   if(select_sell_path)
      return SRP_BAND_SELECTION_SELL_UPPER_REQUIRED;
   selection.buy=true;
   return SRP_BAND_SELECTION_BUY_Step45_REQUIRED;
}

SrpImmediateBandSelectionResult Srp_ContinueImmediateBandSellSelectionManaged(
   const SrpImmediateBandSelectionInputs &settings,
   const double high_handle_buffer1,
   SrpImmediateBandSelection &selection)
{
   selection.buy=false;
   selection.side_adjusted_count=settings.current_side_count;
   selection.writes_last_processed_state=false;
   const double band_gate=settings.point*settings.band_gate_scalar;

   if(settings.sell_runtime<=band_gate+high_handle_buffer1
      || settings.last_processed_time==settings.current_bar_count)
      return SRP_BAND_SELECTION_NOT_SELECTED;

   return SRP_BAND_SELECTION_SELL_Step45_REQUIRED;
}

SrpImmediateBandSelectionResult Srp_ReadImmediateBandSelectionManaged(
   const SrpImmediateBandSelectionInputs &settings,
   const SrpIndicatorHandles &handles,
   SrpImmediateBandSelection &selection)
{
   const SrpImmediateBandSelectionResult first_stage=
      Srp_SelectImmediateBandSideManaged(settings,selection);
   if(first_stage!=SRP_BAND_SELECTION_LOWER_BAND_REQUIRED)
      return first_stage;

   const double lower_buffer_value=Srp_CopyIndicatorBufferValue(
      handles.bands_low,2,0,"BB3");
   const SrpImmediateBandSelectionResult second_stage=
      Srp_ContinueImmediateBandAfterLowerBandManaged(
         settings,lower_buffer_value,selection);
   if(second_stage!=SRP_BAND_SELECTION_SELL_UPPER_REQUIRED)
      return second_stage;

   const double upper_buffer_value=Srp_CopyIndicatorBufferValue(
      handles.bands_high,1,0,"BB2");
   return Srp_ContinueImmediateBandSellSelectionManaged(
      settings,upper_buffer_value,selection);
}

SrpImmediateBandSelectionResult Srp_ApplyImmediateBandStep45ResultManaged(
   const SrpImmediateBandSelectionInputs &settings,
   const bool buy,
   const long step45_result,
   CTrade &trade,
   const string cleanup_requested_symbol,
   const int magic,
   const bool trade_suppressed,
   const int minimum_distance_points,
   SrpPendingOrderCleanupScratch &cleanup_scratch,
   SrpImmediateBandSelection &selection)
{
   selection.buy=buy;
   selection.side_adjusted_count=settings.current_side_count;
   selection.writes_last_processed_state=false;

   int cleanup_count=0;
   if(step45_result<2)
   {
      cleanup_count=Srp_CleanupPendingOrdersManaged(
         trade,cleanup_requested_symbol,magic,(buy ? 4 : 5),
         trade_suppressed,minimum_distance_points,cleanup_scratch);
   }
   selection.side_adjusted_count=settings.current_side_count-cleanup_count;

   if(buy)
   {
      const double buy_limit=settings.point*settings.buy_limit_scalar+
                             settings.buy_runtime;
      if(!(buy_limit<settings.buy_gate_reference
           || settings.buy_gate_reference==0.0))
      {
         selection.writes_last_processed_state=true;
         return SRP_BAND_SELECTION_SIDE_GATES_BLOCKED;
      }
   }
   else
   {
      const double sell_limit=settings.point*settings.sell_limit_scalar+
                              settings.sell_runtime;

      if(!(settings.sell_gate_reference<sell_limit))
      {
         selection.writes_last_processed_state=true;
         return SRP_BAND_SELECTION_SIDE_GATES_BLOCKED;
      }
   }

   if(selection.side_adjusted_count>=settings.maximum_orders
      || (selection.side_adjusted_count<1
          && (settings.direction_mask&1)==0))
   {
      selection.writes_last_processed_state=true;
      return SRP_BAND_SELECTION_SIDE_GATES_BLOCKED;
   }

   if(buy)
   {

      if((uint)settings.branch_mode>1u || settings.global_side_mode==2)
      {
         selection.writes_last_processed_state=true;
         return SRP_BAND_SELECTION_SIDE_GATES_BLOCKED;
      }
   }
   else
   {

      const uint unsigned_mode=(uint)settings.branch_mode;
      if((unsigned_mode!=(uint)0 && unsigned_mode!=(uint)-1)
         || settings.global_side_mode==1)
      {
         selection.writes_last_processed_state=true;
         return SRP_BAND_SELECTION_SIDE_GATES_BLOCKED;
      }
   }

   return buy ? SRP_BAND_SELECTION_BUY_READY
              : SRP_BAND_SELECTION_SELL_READY;
}

SrpImmediateBandSelectionResult Srp_CompleteImmediateBandAfterStep45Managed(
   const SrpImmediateBandSelectionInputs &settings,
   const bool buy,
   CTrade &trade,
   const string cleanup_requested_symbol,
   const int magic,
   const bool trade_suppressed,
   const int minimum_distance_points,
   SrpPendingOrderCleanupScratch &cleanup_scratch,
   SrpImmediateBandSelection &selection)
{
   const long step45_result=
      Srp_ReadStep45SeriesField6Managed(_Symbol);
   return Srp_ApplyImmediateBandStep45ResultManaged(
      settings,buy,step45_result,trade,cleanup_requested_symbol,magic,
      trade_suppressed,minimum_distance_points,cleanup_scratch,selection);
}

SrpImmediateBandRouteResult Srp_ContinueImmediateBandEntryManaged(
   const bool buy,
   const int side_adjusted_count,
   const bool active_signal_flag,
   const bool volatility_filter_enabled,
   const SrpEntryFilterInputs &filter_inputs,
   const SrpPositionEntryCollector &collector,
   SrpEntryOrderInputs &entry_inputs,
   SrpVolatilityConfirmationState &pending_state,
   int &last_processed_state,
   SrpEntryFilterResult &filter_result)
{

   Srp_ApplyPositionEntryContextToOrderInputsManaged(collector,entry_inputs);
   entry_inputs.branch_index=side_adjusted_count;

   filter_result=Srp_EvaluateEntryFilters(filter_inputs);
   if(filter_result==SRP_FILTERS_LOOKBACK_ZERO)
      return SRP_IMMEDIATE_BAND_FILTER_SPECIAL_ERROR;
   if(filter_result!=SRP_FILTERS_PASS)
   {
      last_processed_state=entry_inputs.state_value;
      return SRP_IMMEDIATE_BAND_FILTER_BLOCKED;
   }

   if(!(side_adjusted_count>0 || active_signal_flag))
   {
      last_processed_state=entry_inputs.state_value;
      return SRP_IMMEDIATE_BAND_SIGNAL_GATE_BLOCKED;
   }

   if(volatility_filter_enabled && side_adjusted_count==0)
   {
      Srp_ArmVolatilityConfirmationManaged(buy,entry_inputs.quote,pending_state);
      last_processed_state=entry_inputs.state_value;
      return SRP_IMMEDIATE_BAND_VOLATILITY_ARMED;
   }

   const SrpEntryOrderPathResult ignored_path_result=
      Srp_RunEntryOrderPathManaged(buy,entry_inputs,last_processed_state);
   last_processed_state=entry_inputs.state_value;
   return SRP_IMMEDIATE_BAND_ENTRY_PATH_CALLED;
}

SrpImmediateBandRouteResult Srp_DispatchSelectedImmediateBandEntryManaged(
   const SrpImmediateBandSelection &selection,
   const bool active_signal_flag,
   const bool volatility_filter_enabled,
   const SrpEntryFilterInputs &filter_inputs,
   const SrpPositionEntryCollector &collector,
   SrpEntryOrderInputs &entry_inputs,
   SrpVolatilityConfirmationState &pending_state,
   int &last_processed_state,
   SrpEntryFilterResult &filter_result)
{
   return Srp_ContinueImmediateBandEntryManaged(
      selection.buy,selection.side_adjusted_count,active_signal_flag,
      volatility_filter_enabled,filter_inputs,collector,entry_inputs,
      pending_state,last_processed_state,filter_result);
}

#endif
#ifndef SRP_LIVE_PROFIT_POSITION_MANAGEMENT_MQH
#define SRP_LIVE_PROFIT_POSITION_MANAGEMENT_MQH

void Srp_PrintProfitCloseReasonManaged(const double floating_profit)
{
   const string formatted=DoubleToString(floating_profit,8);
   string message="Closed with profit: ";
   message+=formatted;
   Print(message);
}

#endif

struct SrpLiveBandsRouteSettings
{
   string runtime_symbol;
   string requested_symbol;
   long magic;
   bool trade_suppressed;
   double order_margin_seed_8da90;
   double order_mathmod_divisor_8dae8;
   int total_sl_input_9bef0;
   double max_loss_input_9bf00;
   bool hidden_stop_loss;
   bool hidden_take_profit;

   bool global_tick_block_96240;
   int event_flags_96168;
   bool volatility_filter_enabled_9bf80;
   int pending_signal_9bb60;
   int last_processed_time_960ac;
   double point;
   double band_gate_scalar_8daf0;
   double buy_limit_scalar_8daf8;
   double sell_limit_scalar_8db00;
   int maximum_orders_9be88;
   uchar schedule_permission_local214;
   int global_side_mode_9be30;
   bool active_signal_961b0;
   int volatility_wait_seconds;
   int maximum_price_deviation_points;
   int minimum_distance_points_96164;

};

enum SrpLiveBandsRouteStatus
{
   SRP_LIVE_BANDS_ROUTE_CALLBACK_COMPLETED=0,
   SRP_LIVE_BANDS_ROUTE_PREBAND_CONTEXT_OPEN,
   SRP_LIVE_BANDS_ROUTE_TOTALSL_DIAGNOSTIC_OPEN,
   SRP_LIVE_BANDS_ROUTE_MAXLOSS_DIAGNOSTIC_OPEN,
   SRP_LIVE_BANDS_ROUTE_PROFIT_SCAN_OPEN,
   SRP_LIVE_BANDS_ROUTE_FILTER_ERROR_PATH,
   SRP_LIVE_BANDS_ROUTE_STATE_UNRESOLVED
};

struct SrpLiveBandsRouteResult
{
   SrpLiveBandsRouteStatus status;
   bool callback_completed;
   SrpImmediateBandSelectionResult selection_status;
   SrpImmediateBandSelection selection;
   SrpEntryFilterResult filter_result;
   SrpImmediateBandRouteResult route_result;
   SrpVolatilityConfirmationResult pending_result;
   uint position_close_count;
   int pending_delete_count;
   int signed_cleanup_count;
};

void Srp_ResetLiveBandsRouteResult(SrpLiveBandsRouteResult &out)
{
   out.status=SRP_LIVE_BANDS_ROUTE_STATE_UNRESOLVED;
   out.callback_completed=false;
   out.selection_status=SRP_BAND_SELECTION_NOT_SELECTED;
   out.selection.buy=false;
   out.selection.side_adjusted_count=0;
   out.selection.writes_last_processed_state=false;
   out.filter_result=SRP_FILTERS_PASS;
   out.route_result=SRP_IMMEDIATE_BAND_FILTER_BLOCKED;
   out.pending_result=SRP_VOLATILITY_NOT_PENDING;
   out.position_close_count=0;
   out.pending_delete_count=0;
   out.signed_cleanup_count=0;
}

SrpLiveBandsRouteStatus Srp_RunLiveBandsRouteManaged(
   CTrade &trade,
   const SrpLiveBandsRouteSettings &settings,
   const MqlTick &quote,
   SrpFirstPositionPassResult &first_pass,
   SrpPendingOrderCleanupScratch &pending_cleanup_scratch,
   SrpDynamicProtectionScratch &dynamic_protection_scratch,
   SrpEntryFilterInputs &filter_inputs,
   SrpVolatilityConfirmationState &pending_state,
   int &last_processed_state_960ac,
   SrpIndicatorHandles &indicator_handles,
   SrpLiveBandsRouteResult &out)
{
   Srp_ResetLiveBandsRouteResult(out);
   if(first_pass.status!=SRP_FIRST_POSITION_PASS_TRAILING_COMPLETE)
   {
      out.status=SRP_LIVE_BANDS_ROUTE_PREBAND_CONTEXT_OPEN;
      return out.status;
   }

   Srp_FinalizeInitialPositionRuntimeManaged(first_pass.entry_context);
   SrpPositionEntryCollector collector;
   Srp_CopyPositionEntryCollectorManaged(first_pass.entry_context,collector);

   collector.matching_pending_order_mode=first_pass.direction_multiplier;
   collector.matching_order_min_price=first_pass.minimum_open_price;
   collector.matching_order_max_price=first_pass.maximum_positive_open_price;

   out.position_close_count=0;
   out.pending_delete_count=0;
   out.signed_cleanup_count=0;

   if(Srp_TotalSlPredicateManaged(settings.total_sl_input_9bef0,
                                    first_pass.directional_gap_sum,
                                    settings.point))
   {
      out.position_close_count=Srp_CloseMatchingPositionsNormalManaged(
         trade,settings.runtime_symbol,settings.requested_symbol,
         (int)settings.magic,settings.hidden_stop_loss,
         settings.hidden_take_profit);
      out.pending_delete_count=Srp_CleanupPendingOrdersManaged(
         trade,settings.requested_symbol,(int)settings.magic,-1,
         settings.trade_suppressed,settings.minimum_distance_points_96164,
         pending_cleanup_scratch);
      out.signed_cleanup_count=Srp_SignedCleanupCountManaged(
         out.position_close_count,out.pending_delete_count);
      if(out.signed_cleanup_count>0)
      {
         const double rounded_gap_units=
            Srp_RoundVolumeUnitsManaged(first_pass.directional_gap_sum/
                                         settings.point);
         if(!Srp_PrintTotalSlCleanupNoticeManaged(rounded_gap_units))
         {
            out.status=SRP_LIVE_BANDS_ROUTE_STATE_UNRESOLVED;
            return out.status;
         }
         out.status=SRP_LIVE_BANDS_ROUTE_CALLBACK_COMPLETED;
         out.callback_completed=true;
         return out.status;
      }
   }

   if(Srp_MaxLossPredicateManaged(settings.max_loss_input_9bf00,
                                    first_pass.selector10_sum))
   {
      out.position_close_count=Srp_CloseMatchingPositionsNormalManaged(
         trade,settings.runtime_symbol,settings.requested_symbol,
         (int)settings.magic,settings.hidden_stop_loss,
         settings.hidden_take_profit);
      out.pending_delete_count=Srp_CleanupPendingOrdersManaged(
         trade,settings.requested_symbol,(int)settings.magic,-1,
         settings.trade_suppressed,settings.minimum_distance_points_96164,
         pending_cleanup_scratch);
      out.signed_cleanup_count=Srp_SignedCleanupCountManaged(
         out.position_close_count,out.pending_delete_count);
      if(out.signed_cleanup_count>0)
      {
         if(!Srp_PrintMaxLossCleanupNoticeManaged(
               first_pass.selector10_sum))
         {
            out.status=SRP_LIVE_BANDS_ROUTE_STATE_UNRESOLVED;
            return out.status;
         }
         last_processed_state_960ac=iBars(NULL,(ENUM_TIMEFRAMES)0);
         out.status=SRP_LIVE_BANDS_ROUTE_CALLBACK_COMPLETED;
         out.callback_completed=true;
         return out.status;
      }
   }

   if(first_pass.selector10_sum>3.0)
   {
      Srp_PrintProfitCloseReasonManaged(first_pass.selector10_sum);

      out.position_close_count=Srp_CloseMatchingPositionsNormalManaged(
         trade,settings.runtime_symbol,settings.requested_symbol,
         (int)settings.magic,settings.hidden_stop_loss,
         settings.hidden_take_profit);
      out.pending_delete_count=Srp_CleanupPendingOrdersManaged(
         trade,settings.requested_symbol,(int)settings.magic,-1,
         settings.trade_suppressed,settings.minimum_distance_points_96164,
         pending_cleanup_scratch);
      out.signed_cleanup_count=Srp_SignedCleanupCountManaged(
         out.position_close_count,out.pending_delete_count);
      collector.step23_successful_close_count=(int)out.position_close_count;
      collector.step24_result=out.pending_delete_count;
   }

   Srp_CollectCurrentOrderEntryContextManaged(
      settings.runtime_symbol,settings.magic,settings.order_margin_seed_8da90,
      settings.order_mathmod_divisor_8dae8,collector);
   Srp_CopyPositionEntryCollectorManaged(collector,first_pass.entry_context);

   SrpImmediateBandSelectionInputs selection_inputs;
   selection_inputs.global_tick_block=settings.global_tick_block_96240;
   selection_inputs.event_flags=settings.event_flags_96168;
   selection_inputs.volatility_filter_enabled=
      settings.volatility_filter_enabled_9bf80;
   selection_inputs.pending_signal=settings.pending_signal_9bb60;
   selection_inputs.current_side_count=
      Srp_PositionEntryBranchIndexManaged(collector);

   const int current_bar_count=iBars(NULL,(ENUM_TIMEFRAMES)0);
   selection_inputs.current_bar_count=current_bar_count;
   selection_inputs.last_processed_time=settings.last_processed_time_960ac;
   selection_inputs.point=settings.point;
   selection_inputs.band_gate_scalar=settings.band_gate_scalar_8daf0;
   selection_inputs.buy_limit_scalar=settings.buy_limit_scalar_8daf8;
   selection_inputs.sell_limit_scalar=settings.sell_limit_scalar_8db00;
   selection_inputs.buy_runtime=quote.ask;
   selection_inputs.sell_runtime=quote.bid;
   selection_inputs.buy_gate_reference=collector.matching_order_min_price;
   selection_inputs.sell_gate_reference=collector.matching_order_max_price;
   selection_inputs.maximum_orders=settings.maximum_orders_9be88;
   selection_inputs.direction_mask=settings.schedule_permission_local214;
   selection_inputs.branch_mode=collector.matching_pending_order_mode;
   selection_inputs.global_side_mode=settings.global_side_mode_9be30;

   out.selection_status=Srp_ReadImmediateBandSelectionManaged(
      selection_inputs,indicator_handles,out.selection);
   if(out.selection_status==SRP_BAND_SELECTION_OUTER_TICK_BLOCKED)
   {
      last_processed_state_960ac=current_bar_count;
      out.status=SRP_LIVE_BANDS_ROUTE_CALLBACK_COMPLETED;
      out.callback_completed=true;
      return out.status;
   }

   SrpEntryOrderInputs order_inputs;
   Srp_LoadEntryOrderConfiguration(settings.runtime_symbol,order_inputs);
   order_inputs.quote=quote;
   order_inputs.point=settings.point;
   order_inputs.broker_minimum_distance_points=
      settings.minimum_distance_points_96164;
   order_inputs.state_value=current_bar_count;
   Srp_ApplyPositionEntryContextToOrderInputsManaged(collector,order_inputs);

   if(out.selection_status==SRP_BAND_SELECTION_PENDING_ROUTE)
   {
      out.pending_result=Srp_ProcessPendingVolatilityFromContextManaged(
         settings.volatility_filter_enabled_9bf80,
         settings.volatility_wait_seconds,settings.maximum_price_deviation_points,
         order_inputs,collector,pending_state,last_processed_state_960ac);
      out.status=SRP_LIVE_BANDS_ROUTE_CALLBACK_COMPLETED;
      out.callback_completed=true;
      return out.status;
   }

   if(out.selection_status!=SRP_BAND_SELECTION_BUY_Step45_REQUIRED &&
      out.selection_status!=SRP_BAND_SELECTION_SELL_Step45_REQUIRED)
   {

      out.status=SRP_LIVE_BANDS_ROUTE_CALLBACK_COMPLETED;
      out.callback_completed=true;
      return out.status;
   }

   const bool buy=(out.selection_status==SRP_BAND_SELECTION_BUY_Step45_REQUIRED);
   out.selection_status=Srp_CompleteImmediateBandAfterStep45Managed(
      selection_inputs,buy,trade,settings.runtime_symbol,(int)settings.magic,
      settings.trade_suppressed,settings.minimum_distance_points_96164,
      pending_cleanup_scratch,out.selection);
   if(out.selection_status==SRP_BAND_SELECTION_SIDE_GATES_BLOCKED)
   {
      last_processed_state_960ac=current_bar_count;
      out.status=SRP_LIVE_BANDS_ROUTE_CALLBACK_COMPLETED;
      out.callback_completed=true;
      return out.status;
   }
   if(out.selection_status!=SRP_BAND_SELECTION_BUY_READY &&
      out.selection_status!=SRP_BAND_SELECTION_SELL_READY)
   {
      out.status=SRP_LIVE_BANDS_ROUTE_CALLBACK_COMPLETED;
      out.callback_completed=true;
      return out.status;
   }

   out.route_result=Srp_DispatchSelectedImmediateBandEntryManaged(
      out.selection,settings.active_signal_961b0,
      settings.volatility_filter_enabled_9bf80,filter_inputs,collector,
      order_inputs,pending_state,last_processed_state_960ac,
      out.filter_result);
   if(out.route_result==SRP_IMMEDIATE_BAND_FILTER_SPECIAL_ERROR)
   {
      out.status=SRP_LIVE_BANDS_ROUTE_FILTER_ERROR_PATH;
      return out.status;
   }

   out.status=SRP_LIVE_BANDS_ROUTE_CALLBACK_COMPLETED;
   out.callback_completed=true;
   return out.status;
}

#endif

struct SrpLiveNonSarInputs
{
   int stop_loss_points;
   int take_profit_points;
   int trailing_activation_points;
   int trailing_distance_points;
   int trailing_step_points;
   bool volatility_filter_enabled;
   int volatility_wait_seconds;
   int maximum_price_deviation_points;
};

void Srp_LoadLiveNonSarInputsManaged(SrpLiveNonSarInputs &inputs)
{
   inputs.stop_loss_points=StopLoss;
   inputs.take_profit_points=TakeProfit;
   inputs.trailing_activation_points=TrailingStopActivation;
   inputs.trailing_distance_points=TrailingStopDistance;
   inputs.trailing_step_points=TrailingStopStep;
   inputs.volatility_filter_enabled=EnableVolatilityFilter;
   inputs.volatility_wait_seconds=VolatilityCheckSeconds;
   inputs.maximum_price_deviation_points=MaxPriceDeviationPoints;
}

enum SrpLiveNonSarContinuationStatus
{
   SRP_LIVE_NON_SAR_CALLBACK_COMPLETED=0,
   SRP_LIVE_NON_SAR_HANDOFF_REQUIRED,
   SRP_LIVE_NON_SAR_PRELUDE_STATE_OPEN,
   SRP_LIVE_NON_SAR_FIRST_PASS_OPEN,
   SRP_LIVE_NON_SAR_LIVE_ROUTE_OPEN
};

struct SrpLiveNonSarContinuationResult
{
   SrpLiveNonSarContinuationStatus status;
   int next_initial_route;
   bool callback_completed;
   SrpFirstPositionPassResult first_pass;
   SrpEntryFilterInputs filter_inputs;
   SrpLiveBandsRouteResult live_route;
};

SrpLiveNonSarContinuationStatus Srp_ContinueLiveNonSarAfterPreludeManaged(
   CTrade &trade,
   CPositionInfo *position,
   const SrpTesterSarPipelineSettings &settings,
   SrpTesterSarPipelineState &state,
   const SrpTesterSarPipelineResult &prefix_and_prelude,
   const SrpLiveNonSarInputs &live_inputs,
   SrpIndicatorHandles &indicator_handles,
   const int &tick_activity_count_9bb04,
   int &last_processed_state_960ac,
   int &pending_side_9bb60,
   long &pending_started_seconds_9bb58,
   double &pending_base_price_9bb68,
   SrpLiveNonSarContinuationResult &out)
{
   out.status=SRP_LIVE_NON_SAR_HANDOFF_REQUIRED;
   out.next_initial_route=0;
   out.callback_completed=false;
   Srp_ResetFirstPositionPassResult(out.first_pass);
   Srp_ResetLiveBandsRouteResult(out.live_route);

   if(prefix_and_prelude.status!=
         SRP_TESTER_SAR_PIPELINE_NON_SAR_CONTINUATION_REQUIRED ||
      prefix_and_prelude.next_initial_route!=0x6FEFE ||
      prefix_and_prelude.prelude.status!=SRP_PREPOSITION_CONTINUE_TO_FIRST_PASS)
      return SRP_LIVE_NON_SAR_HANDOFF_REQUIRED;

   out.next_initial_route=0x6FEFE;

   const SrpFirstPositionPassStatus first_status=
      Srp_RunOnTickFirstPositionPassManaged(
         trade,position,settings.runtime_symbol,(long)settings.magic,
         settings.hidden_stop_loss,settings.hidden_take_profit,
         live_inputs.stop_loss_points,live_inputs.take_profit_points,
         live_inputs.trailing_activation_points,
         live_inputs.trailing_distance_points,
         live_inputs.trailing_step_points,settings.minimum_distance_points,
         prefix_and_prelude.prefix.tick,settings.point,
         state.day_scoped_storage_96168,out.first_pass);

   if(first_status!=SRP_FIRST_POSITION_PASS_TRAILING_COMPLETE)
   {
      out.status=SRP_LIVE_NON_SAR_FIRST_PASS_OPEN;
      out.next_initial_route=out.first_pass.failed_route;
      return SRP_LIVE_NON_SAR_FIRST_PASS_OPEN;
   }

   Srp_LoadEntryFilterInputs(settings.runtime_symbol,PERIOD_CURRENT,
      indicator_handles.atr,state.cooldown_time_seconds,
      tick_activity_count_9bb04,out.filter_inputs);

   SrpLiveBandsRouteSettings route_settings;
   route_settings.runtime_symbol=settings.runtime_symbol;

   route_settings.requested_symbol=settings.runtime_symbol;
   route_settings.magic=(long)settings.magic;
   route_settings.trade_suppressed=settings.trade_suppressed;

   route_settings.order_margin_seed_8da90=10.0;                
   route_settings.order_mathmod_divisor_8dae8=2.0;                
   route_settings.total_sl_input_9bef0=settings.total_sl_input;
   route_settings.max_loss_input_9bf00=settings.max_loss_input;
   route_settings.hidden_stop_loss=settings.hidden_stop_loss;
   route_settings.hidden_take_profit=settings.hidden_take_profit;
   route_settings.global_tick_block_96240=state.timer_state.news_status;
   route_settings.event_flags_96168=(int)(uint)state.day_scoped_storage_96168;
   route_settings.volatility_filter_enabled_9bf80=
      live_inputs.volatility_filter_enabled;
   route_settings.pending_signal_9bb60=pending_side_9bb60;
   route_settings.last_processed_time_960ac=last_processed_state_960ac;
   route_settings.point=settings.point;
   route_settings.band_gate_scalar_8daf0=20.0;                
   route_settings.buy_limit_scalar_8daf8=50.0;                
   route_settings.sell_limit_scalar_8db00=-50.0;                
   route_settings.maximum_orders_9be88=settings.max_orders_9be88;
   route_settings.schedule_permission_local214=
      (prefix_and_prelude.prefix.schedule_allows_entries ? (uchar)1 : (uchar)0);
   route_settings.global_side_mode_9be30=settings.trade_direction_9be30;

   route_settings.active_signal_961b0=state.timer_state.external_filter.trading_allowed;
   route_settings.volatility_wait_seconds=live_inputs.volatility_wait_seconds;
   route_settings.maximum_price_deviation_points=
      live_inputs.maximum_price_deviation_points;
   route_settings.minimum_distance_points_96164=
      settings.minimum_distance_points;

   SrpVolatilityConfirmationState pending_confirmation;
   pending_confirmation.side=pending_side_9bb60;
   pending_confirmation.started_seconds=pending_started_seconds_9bb58;
   pending_confirmation.base_price=pending_base_price_9bb68;
   const SrpLiveBandsRouteStatus route_status=Srp_RunLiveBandsRouteManaged(
      trade,route_settings,prefix_and_prelude.prefix.tick,out.first_pass,
      state.pending_scratch,state.dynamic_scratch,out.filter_inputs,
      pending_confirmation,last_processed_state_960ac,indicator_handles,
      out.live_route);

   pending_side_9bb60=pending_confirmation.side;
   pending_started_seconds_9bb58=pending_confirmation.started_seconds;
   pending_base_price_9bb68=pending_confirmation.base_price;

   if(route_status==SRP_LIVE_BANDS_ROUTE_CALLBACK_COMPLETED)
   {
      out.status=SRP_LIVE_NON_SAR_CALLBACK_COMPLETED;
      out.callback_completed=true;
      out.next_initial_route=0x7515B;
      return SRP_LIVE_NON_SAR_CALLBACK_COMPLETED;
   }

   out.status=SRP_LIVE_NON_SAR_LIVE_ROUTE_OPEN;

   out.next_initial_route=0;
   return SRP_LIVE_NON_SAR_LIVE_ROUTE_OPEN;
}

#endif

#endif // SRP_CLEAN_LIVE_NON_SAR_ROUTE_MQH
