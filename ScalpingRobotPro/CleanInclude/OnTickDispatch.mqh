//+------------------------------------------------------------------+
//| OnTickDispatch.mqh                                               |
//| 模块：SAR 入场与挂单操作                                                 |
//+------------------------------------------------------------------+
/// @file OnTickDispatch.mqh
/// @brief 包含保护条件判断、SAR 信号入场逻辑以及挂单创建/修改/删除操作。
/// @note 无损提取自 SRP_TESTER_SAR_DISPATCH_MQH。
#ifndef SRP_CLEAN_ONTICK_DISPATCH_MQH
#define SRP_CLEAN_ONTICK_DISPATCH_MQH

#ifndef SRP_TESTER_SAR_DISPATCH_MQH
#define SRP_TESTER_SAR_DISPATCH_MQH

#ifndef SRP_SAR_ENTRY_MQH
#define SRP_SAR_ENTRY_MQH

struct SrpSarEntryInputs
{

   int matched_position_count;             
   int max_orders;                                  
   bool local_214_nonzero;                                                      
   int daily_flag;                                                                

   int trade_direction;

   double m_state;                                   
   double k_value;                                   
   double k2_value;                                   
   double point;                                     
   int padding_points;                               

   double close0;
   double sar_buffer0_shift0;
};

struct SrpSarEntryDecision
{
   bool has_signal;
   int order_type_code;                                                             
};

bool Srp_EvaluateSarEntry(const SrpSarEntryInputs &settings,
                          SrpSarEntryDecision &decision)
{
   decision.has_signal=false;
   decision.order_type_code=-1;

   if(settings.matched_position_count>=settings.max_orders)
      return false;
   if(!settings.local_214_nonzero && settings.matched_position_count<=0)
      return false;
   if(settings.daily_flag!=0)
      return false;

   const double m=settings.m_state;
   const double k_times_point=settings.k_value*settings.point;
   const double k2_times_point=settings.k2_value*settings.point;
   const double padding=settings.padding_points*settings.point;

   if((m>k_times_point) && (settings.trade_direction!=2))
   {
      if(settings.close0<settings.sar_buffer0_shift0-padding)
      {
         decision.has_signal=true;
         decision.order_type_code=4;                       
         return true;
      }
      return false;
   }

   if((m<=k_times_point || settings.trade_direction==2)
      && (k2_times_point>m) && (settings.trade_direction!=1)
      && (settings.close0>settings.sar_buffer0_shift0+padding))
   {
      decision.has_signal=true;
      decision.order_type_code=5;                        
      return true;
   }

   return false;
}

#endif
#ifndef SRP_ONTICK_POST_SCAN_COMPOSITION_MQH
#define SRP_ONTICK_POST_SCAN_COMPOSITION_MQH

#ifndef SRP_PROTECTION_PREDICATES_MQH
#define SRP_PROTECTION_PREDICATES_MQH

bool Srp_TotalSlPredicateManaged(const int total_sl,
                                 const double managed_difference,
                                 const double point)
{
   if(total_sl==0 || point==0.0)
      return false;
   const double rounded_units=
      Srp_RoundVolumeUnitsManaged(managed_difference/point);

   const uint negative_bits=(uint)0-(uint)total_sl;
   const int negative_threshold=(int)negative_bits;
   return (double)negative_threshold>=rounded_units;
}

bool Srp_MaxLossPredicateManaged(const double max_loss,
                                  const double managed_metric)
{

   const double opposite=-max_loss;
   if(max_loss==opposite)
      return false;
   return opposite>=managed_metric;
}

bool Srp_TimerDailyProfitClosePredicateManaged(const double daily_profit,
                                               const bool daily_close_flag)
{

   if(daily_profit==0.0)
      return false;
   return 0.0>=daily_profit && !daily_close_flag;
}

#endif

enum SrpPostScanCompositionStatus
{
   SRP_POST_SCAN_ORDER_CONTEXT_READY=0,
   SRP_POST_SCAN_TOTALSL_NOTICE_EXIT,
   SRP_POST_SCAN_MAXLOSS_NOTICE_EXIT,
   SRP_POST_SCAN_LOTS_CLOSE_EXIT,
   SRP_POST_SCAN_DIAGNOSTIC_STRING_ERROR,
   SRP_POST_SCAN_DYNAMIC_SCAN_UNRESOLVED
};

struct SrpPostScanCompositionResult
{
   SrpPostScanCompositionStatus status;
   bool total_sl_predicate;
   bool max_loss_predicate;
   bool lots_predicate;
   uint position_close_count;
   int pending_delete_count;
   int signed_cleanup_count;
};

int Srp_SignedCleanupCountManaged(const uint position_count,
                                   const int pending_count)
{
   return (int)((uint)position_count+(uint)pending_count);
}

bool Srp_PrintTotalSlCleanupNoticeManaged(const double rounded_gap_units)
{
   string message="Close all trades on Total SL :";
   if(!StringAdd(message,DoubleToString(rounded_gap_units,0)))
      return false;
   if(!StringAdd(message,"p"))
      return false;
   Print(message);
   return true;
}

bool Srp_PrintMaxLossCleanupNoticeManaged(const double selector10_sum)
{
   string message="Close all trades on max loss: ";
   if(!StringAdd(message,DoubleToString(selector10_sum,2)))
      return false;

   if(!StringAdd(message,AccountInfoString((ENUM_ACCOUNT_INFO_STRING)36)))
      return false;
   Print(message);
   return true;
}

SrpPostScanCompositionStatus Srp_ContinueOnTickAfterDynamicScanManaged(
   CTrade &trade,
   const SrpDynamicPositionScanResult &scan,
   const int total_sl_input,
   const double max_loss_input,
   const double lots_input,
   const double lots_limit_factor_8db18,
   const double point,
   const string runtime_symbol,
   const string requested_symbol,
   const int magic,
   const bool hidden_stop_loss,
   const bool hidden_take_profit,
   const bool trade_suppressed,
   const int minimum_distance_points,
   SrpPendingOrderCleanupScratch &pending_scratch,
   SrpPostScanCompositionResult &result)
{
   result.status=SRP_POST_SCAN_DYNAMIC_SCAN_UNRESOLVED;
   result.total_sl_predicate=false;
   result.max_loss_predicate=false;
   result.lots_predicate=false;
   result.position_close_count=0;
   result.pending_delete_count=0;
   result.signed_cleanup_count=0;

   if(scan.status!=SRP_DYNAMIC_SCAN_COMPLETE)
      return result.status;

   result.total_sl_predicate=Srp_TotalSlPredicateManaged(
      total_sl_input,scan.directional_gap_sum,point);
   if(result.total_sl_predicate)
   {
      result.position_close_count=Srp_CloseMatchingPositionsNormalManaged(
         trade,runtime_symbol,requested_symbol,magic,
         hidden_stop_loss,hidden_take_profit);
      result.pending_delete_count=Srp_CleanupPendingOrdersManaged(
         trade,requested_symbol,magic,-1,trade_suppressed,
         minimum_distance_points,pending_scratch);
      result.signed_cleanup_count=Srp_SignedCleanupCountManaged(
         result.position_close_count,result.pending_delete_count);
      if(result.signed_cleanup_count>0)
      {
         const double rounded_gap_units=
            Srp_RoundVolumeUnitsManaged(scan.directional_gap_sum/point);
         if(!Srp_PrintTotalSlCleanupNoticeManaged(rounded_gap_units))
         {
            result.status=SRP_POST_SCAN_DIAGNOSTIC_STRING_ERROR;
            return result.status;
         }
         result.status=SRP_POST_SCAN_TOTALSL_NOTICE_EXIT;
         return result.status;
      }
   }

   result.max_loss_predicate=Srp_MaxLossPredicateManaged(
      max_loss_input,scan.selector10_sum);
   if(result.max_loss_predicate)
   {
      result.position_close_count=Srp_CloseMatchingPositionsNormalManaged(
         trade,runtime_symbol,requested_symbol,magic,
         hidden_stop_loss,hidden_take_profit);
      result.pending_delete_count=Srp_CleanupPendingOrdersManaged(
         trade,requested_symbol,magic,-1,trade_suppressed,
         minimum_distance_points,pending_scratch);
      result.signed_cleanup_count=Srp_SignedCleanupCountManaged(
         result.position_close_count,result.pending_delete_count);
      if(result.signed_cleanup_count>0)
      {
         if(!Srp_PrintMaxLossCleanupNoticeManaged(scan.selector10_sum))
         {
            result.status=SRP_POST_SCAN_DIAGNOSTIC_STRING_ERROR;
            return result.status;
         }
         result.status=SRP_POST_SCAN_MAXLOSS_NOTICE_EXIT;
         return result.status;
      }
   }

   result.lots_predicate=(scan.selector10_sum>
                          lots_input*lots_limit_factor_8db18);
   if(result.lots_predicate)
   {
      result.position_close_count=Srp_CloseMatchingPositionsNormalManaged(
         trade,runtime_symbol,requested_symbol,magic,
         hidden_stop_loss,hidden_take_profit);
      result.pending_delete_count=0;
      result.signed_cleanup_count=(int)result.position_close_count;
      if((int)result.position_close_count>0)
      {

         result.status=SRP_POST_SCAN_LOTS_CLOSE_EXIT;
         return result.status;
      }
   }

   result.status=SRP_POST_SCAN_ORDER_CONTEXT_READY;
   return result.status;
}

#endif
#ifndef SRP_TESTER_SAR_ORDER_CONTEXT_MQH
#define SRP_TESTER_SAR_ORDER_CONTEXT_MQH

#include <Trade/Trade.mqh>
#ifndef SRP_PENDING_ORDER_OPERATIONS_MQH
#define SRP_PENDING_ORDER_OPERATIONS_MQH

#include <Trade/Trade.mqh>

bool Srp_CheckPendingPriceDistanceManaged(
   const string symbol,const int order_type,const double requested_price,
   const int minimum_distance_points)
{
   MqlTick tick;
   const bool ignored_tick_result=SymbolInfoTick(symbol,tick);
   const double point=SymbolInfoDouble(symbol,(ENUM_SYMBOL_INFO_DOUBLE)16);
   const bool is_tester=(MQLInfoInteger((ENUM_MQL_INFO_INTEGER)6)!=0);
   double padding=0.0;
   if(is_tester)
      padding=20.0*point+0.0;                      

   double gap=0.0;
   switch(order_type)
   {
      case 2:gap=(tick.ask-requested_price)-padding;break;
      case 3:gap=(requested_price-tick.bid)-padding;break;
      case 4:gap=(requested_price-tick.ask)-padding;break;
      case 5:gap=(tick.bid-requested_price)-padding;break;
      default:return true;                                                  
   }
   const double minimum_gap=point*(double)minimum_distance_points;

   return !(minimum_gap>=gap);
}

bool Srp_DeletePendingOrderManaged(CTrade &trade,const ulong ticket)
{
   return trade.OrderDelete(ticket);
}

#endif

enum SrpTesterSarOrderContextStatus
{
   SRP_TESTER_SAR_ORDER_CONTEXT_READY=0,
   SRP_TESTER_SAR_ORDER_CONTEXT_TRADE_OBJECT_FATAL
};

struct SrpTesterSarOrderContextInputs
{

   int initial_local_2dc_position_count;
   double minimum_open_price_xmm12;
   double maximum_open_price_xmm11;

   long expected_magic_9be18;
   string runtime_symbol_9bd28;
   double point_9bd18;
   double movement_960a0;
   int last_buy_timestamp_960a8;
   int last_sell_timestamp_96098;
   uchar cooldown_window_96078;
   int minimum_distance_points_96164;
   bool trade_object_available;
};

struct SrpTesterSarOrderContextResult
{
   SrpTesterSarOrderContextStatus status;
   int fatal_initial_route;
   int orders_total_snapshot;
   int matching_order_count;
   int local_2dc_after_order_scan;
   double extra_margin_xmm9;
   double minimum_open_price_xmm12;
   double maximum_open_price_xmm11;
   int order_delete_attempt_count;
   ulong last_order_delete_ticket;
};

int Srp_TesterSarCvttDoubleToInt32Managed(const double value)
{

   if(!MathIsValidNumber(value) || value < -2147483648.0 ||
      value >= 2147483648.0)
      return (int)0x80000000;
   return (int)value;
}

void Srp_TesterSarFoldOrderOpenPriceManaged(
   const double runtime_local,
   double &minimum_open_price_xmm12,
   double &maximum_open_price_xmm11)
{

   if(minimum_open_price_xmm12==0.0 ||
      runtime_local<minimum_open_price_xmm12)
      minimum_open_price_xmm12=runtime_local;

   if(runtime_local>maximum_open_price_xmm11)
      maximum_open_price_xmm11=runtime_local;
}

SrpTesterSarOrderContextStatus Srp_RunTesterSarOrderContextManaged(
   CTrade &trade,
   const SrpTesterSarOrderContextInputs &settings,
   SrpPendingOrderCleanupScratch &scratch,
   SrpTesterSarOrderContextResult &out)
{
   out.status=SRP_TESTER_SAR_ORDER_CONTEXT_READY;
   out.fatal_initial_route=0;
   out.orders_total_snapshot=0;
   out.matching_order_count=0;
   out.local_2dc_after_order_scan=settings.initial_local_2dc_position_count;
   out.extra_margin_xmm9=100.0;                                      
   out.minimum_open_price_xmm12=settings.minimum_open_price_xmm12;
   out.maximum_open_price_xmm11=settings.maximum_open_price_xmm11;
   out.order_delete_attempt_count=0;
   out.last_order_delete_ticket=0;

   const int total=OrdersTotal();
   out.orders_total_snapshot=total;
   if(total<=0)
      return out.status;

   int cursor=(int)((uint)total+1u);
   while(true)
   {
      const int index=(int)((uint)cursor-2u);

      do
      {

      const ulong ticket=OrderGetTicket(index);
      const double property9_before_margin=OrderGetDouble(
         (ENUM_ORDER_PROPERTY_DOUBLE)9);
      const double property8_before_margin=OrderGetDouble(
         (ENUM_ORDER_PROPERTY_DOUBLE)8);
      const string margin_symbol=OrderGetString(
         (ENUM_ORDER_PROPERTY_STRING)0);
      const long type_before_margin=OrderGetInteger(
         (ENUM_ORDER_PROPERTY_INTEGER)4);
      const int margin_action=Srp_TesterSarCvttDoubleToInt32Managed(
         MathMod((double)type_before_margin,2.0));                

      double margin_output=0.0;
      const bool ignored_order_calc_margin_result=OrderCalcMargin(
         (ENUM_ORDER_TYPE)margin_action,margin_symbol,
         property8_before_margin,property9_before_margin,margin_output);
      out.extra_margin_xmm9+=margin_output;

      if(OrderGetInteger((ENUM_ORDER_PROPERTY_INTEGER)15)!=
         settings.expected_magic_9be18)
         break;
      const string matching_order_symbol=OrderGetString(
         (ENUM_ORDER_PROPERTY_STRING)0);
      if(matching_order_symbol!=settings.runtime_symbol_9bd28)
         break;

      out.matching_order_count=(int)((uint)out.matching_order_count+1u);
      out.local_2dc_after_order_scan=(int)(
         (uint)out.local_2dc_after_order_scan+1u);

      const long order_type=OrderGetInteger(
         (ENUM_ORDER_PROPERTY_INTEGER)4);
      const double order_open_price=OrderGetDouble(
         (ENUM_ORDER_PROPERTY_DOUBLE)9);
      if(order_type>5)
         break;

      if(order_type==4)
      {
         const int now=(int)TimeCurrent();
         const int elapsed=(int)((uint)now-
                                 (uint)settings.last_buy_timestamp_960a8);
         if(elapsed<=(int)settings.cooldown_window_96078)
         {
            Srp_TesterSarFoldOrderOpenPriceManaged(
               order_open_price,out.minimum_open_price_xmm12,
               out.maximum_open_price_xmm11);
            break;
         }

         const double positive_threshold=70.0*settings.point_9bd18;
         if(!(positive_threshold>settings.movement_960a0))
         {
            Srp_TesterSarFoldOrderOpenPriceManaged(
               order_open_price,out.minimum_open_price_xmm12,
               out.maximum_open_price_xmm11);
            break;
         }

         if(!Srp_CheckPendingPriceDistanceManaged(
               settings.runtime_symbol_9bd28,4,order_open_price,
               settings.minimum_distance_points_96164))
         {
            Srp_TesterSarFoldOrderOpenPriceManaged(
               order_open_price,out.minimum_open_price_xmm12,
               out.maximum_open_price_xmm11);
            break;
         }

         ResetLastError();
         scratch.global_9bd10=0;
         scratch.global_9bd80=0;
         scratch.global_9bd88=0;
         if(!settings.trade_object_available)
         {
            out.status=SRP_TESTER_SAR_ORDER_CONTEXT_TRADE_OBJECT_FATAL;
            out.fatal_initial_route=0x77BAA;
            return out.status;
         }

         ++out.order_delete_attempt_count;
         out.last_order_delete_ticket=ticket;
         const bool ignored_order_delete_result=
            Srp_DeletePendingOrderManaged(trade,ticket);
         break;                                                 
      }

      if(order_type==5)
      {
         const int now=(int)TimeCurrent();
         const int elapsed=(int)((uint)now-
                                 (uint)settings.last_sell_timestamp_96098);
         if(elapsed<=(int)settings.cooldown_window_96078)
         {
            Srp_TesterSarFoldOrderOpenPriceManaged(
               order_open_price,out.minimum_open_price_xmm12,
               out.maximum_open_price_xmm11);
            break;
         }

         const double negative_threshold=-70.0*settings.point_9bd18;
         if(!(settings.movement_960a0>negative_threshold))
         {
            Srp_TesterSarFoldOrderOpenPriceManaged(
               order_open_price,out.minimum_open_price_xmm12,
               out.maximum_open_price_xmm11);
            break;
         }

         if(!Srp_CheckPendingPriceDistanceManaged(
               settings.runtime_symbol_9bd28,5,order_open_price,
               settings.minimum_distance_points_96164))
         {
            Srp_TesterSarFoldOrderOpenPriceManaged(
               order_open_price,out.minimum_open_price_xmm12,
               out.maximum_open_price_xmm11);
            break;
         }

         ResetLastError();
         scratch.global_9bd10=0;
         scratch.global_9bd80=0;
         scratch.global_9bd88=0;
         if(!settings.trade_object_available)
         {
            out.status=SRP_TESTER_SAR_ORDER_CONTEXT_TRADE_OBJECT_FATAL;
            out.fatal_initial_route=0x77BCA;
            return out.status;
         }

         ++out.order_delete_attempt_count;
         out.last_order_delete_ticket=ticket;
         const bool ignored_order_delete_result=
            Srp_DeletePendingOrderManaged(trade,ticket);
         break;                                                 
      }

      Srp_TesterSarFoldOrderOpenPriceManaged(
         order_open_price,out.minimum_open_price_xmm12,
         out.maximum_open_price_xmm11);
      }
      while(false);

      cursor=(int)((uint)cursor-1u);
      if((uint)cursor<=1u)
         break;
   }

   return out.status;
}

#endif

enum SrpTesterSarDispatchStatus
{
   SRP_TESTER_SAR_NO_ENTRY=0,
   SRP_TESTER_SAR_BUY_STOP_ATTEMPTED,
   SRP_TESTER_SAR_SELL_STOP_ATTEMPTED,
   SRP_TESTER_SAR_PRE_GATE_BLOCKED,
   SRP_TESTER_SAR_DISTANCE_REJECTED,
   SRP_TESTER_SAR_VOLUME_LIMIT_REJECTED,
   SRP_TESTER_SAR_MARGIN_REJECTED,
   SRP_TESTER_SAR_ORDER_CAPACITY_REJECTED
};

struct SrpTesterSarDispatchInputs
{

   int branch_index_2dc;
   int max_orders_9be88;
   bool schedule_gate_local_214;
   uchar day_latch_96168_low_byte;

   int trade_direction_9be30;
   double movement_960a0;
   double k_8db28;
   double k2_8db48;
   double point_9bd18;
   int padding_points_9607c;
   int minimum_distance_points_96164;
   double buy_volume_xmm6;
   double extra_margin_xmm9;
   double minimum_open_price_xmm12;
   double maximum_open_price_xmm11;
   MqlTick quote;

   int sar_handle_9bb50;
   string symbol_9bd28;
   int magic_9be18;
   int max_slippage_9bf08;
   string order_comment;
};

struct SrpTesterSarDispatchResult
{
   SrpTesterSarDispatchStatus status;
   int order_type_code;
   double sar_value;
   double close0;
   double runtime_price;
   double remaining_volume;
   bool margin_guard_passed;
   bool order_send_called;
   int timestamp_written;
};

double Srp_CopyCloseCurrentBarValueManaged(const string symbol)
{
   double output[1];
   const int copied=CopyClose(symbol,PERIOD_CURRENT,0,1,output);
   if(copied<=0)
      return 0.0;
   return output[0];
}

SrpTesterSarDispatchStatus Srp_DispatchTesterSarEntryManaged(
   const SrpTesterSarDispatchInputs &settings,
   int &last_buy_timestamp_960a8,
   int &last_sell_timestamp_96098,
   SrpTesterSarDispatchResult &out)
{
   out.status=SRP_TESTER_SAR_NO_ENTRY;
   out.order_type_code=-1;
   out.sar_value=0.0;
   out.close0=0.0;
   out.runtime_price=0.0;
   out.remaining_volume=0.0;
   out.margin_guard_passed=false;
   out.order_send_called=false;
   out.timestamp_written=0;

   if(settings.branch_index_2dc>=settings.max_orders_9be88 ||
      (!settings.schedule_gate_local_214 && settings.branch_index_2dc<=0) ||
      settings.day_latch_96168_low_byte!=0)
   {
      out.status=SRP_TESTER_SAR_PRE_GATE_BLOCKED;
      return out.status;
   }

   const double k_point=settings.k_8db28*settings.point_9bd18;
   const double k2_point=settings.k2_8db48*settings.point_9bd18;
   const double pad=(double)settings.padding_points_9607c*
                    settings.point_9bd18;

   const bool sell_leg=!(settings.movement_960a0>k_point) ||
                       settings.trade_direction_9be30==2;

   if(!sell_leg)
   {
      out.sar_value=Srp_CopyIndicatorBufferValue(
         settings.sar_handle_9bb50,0,0,"sar");
      out.close0=Srp_CopyCloseCurrentBarValueManaged(settings.symbol_9bd28);
      if(!(out.close0<out.sar_value-pad))
         return out.status;

      if(!(settings.minimum_open_price_xmm12==0.0 ||
           settings.minimum_open_price_xmm12>settings.quote.ask+pad))
         return out.status;

      out.runtime_price=Srp_NormalizeEntryPriceManaged(
         settings.quote.ask+pad);
      const double distance=(double)settings.minimum_distance_points_96164*
                            settings.point_9bd18;
      if(out.runtime_price-settings.quote.ask<=distance)
      {
         Print(" Buystop price is too close - block new trades");
         out.status=SRP_TESTER_SAR_DISTANCE_REJECTED;
         return out.status;
      }

      out.remaining_volume=Srp_CollectRemainingVolumeManaged(
         settings.symbol_9bd28);
      if(settings.buy_volume_xmm6>out.remaining_volume)
      {
         out.status=SRP_TESTER_SAR_VOLUME_LIMIT_REJECTED;
         return out.status;
      }

      out.margin_guard_passed=Srp_MarginGuardManaged(
         settings.symbol_9bd28,settings.buy_volume_xmm6,
         ORDER_TYPE_BUY_STOP,out.runtime_price,
         settings.extra_margin_xmm9);
      if(!out.margin_guard_passed)
      {
         out.status=SRP_TESTER_SAR_MARGIN_REJECTED;
         return out.status;
      }
      if(!Srp_HasAccountOrderCapacityManaged())
      {
         out.status=SRP_TESTER_SAR_ORDER_CAPACITY_REJECTED;
         return out.status;
      }

      Srp_SendPendingOrderManaged(
         settings.symbol_9bd28,4,settings.buy_volume_xmm6,
         out.runtime_price,settings.max_slippage_9bf08,
         settings.order_comment,settings.magic_9be18);
      out.order_send_called=true;
      last_buy_timestamp_960a8=(int)TimeCurrent();
      out.timestamp_written=last_buy_timestamp_960a8;
      out.order_type_code=4;
      out.status=SRP_TESTER_SAR_BUY_STOP_ATTEMPTED;
      return out.status;
   }

   if(!(k2_point>settings.movement_960a0) ||
      settings.trade_direction_9be30==1)
      return out.status;

   out.sar_value=Srp_CopyIndicatorBufferValue(
      settings.sar_handle_9bb50,0,0,"sar");
   out.close0=Srp_CopyCloseCurrentBarValueManaged(settings.symbol_9bd28);

   if(!(out.close0>out.sar_value+pad))
      return out.status;

   if(!(settings.quote.bid-pad>settings.maximum_open_price_xmm11))
      return out.status;

   out.runtime_price=Srp_NormalizeEntryPriceManaged(
      settings.quote.bid-pad);
   const double distance=(double)settings.minimum_distance_points_96164*
                         settings.point_9bd18;
   if(settings.quote.bid-out.runtime_price<=distance)
   {
      Print(" Sellstop price is too close - block new trades");
      out.status=SRP_TESTER_SAR_DISTANCE_REJECTED;
      return out.status;
   }

   out.remaining_volume=Srp_CollectRemainingVolumeManaged(
      settings.symbol_9bd28);
   if(settings.buy_volume_xmm6>out.remaining_volume)
   {
      out.status=SRP_TESTER_SAR_VOLUME_LIMIT_REJECTED;
      return out.status;
   }

   out.margin_guard_passed=Srp_MarginGuardManaged(
      settings.symbol_9bd28,settings.buy_volume_xmm6,
      ORDER_TYPE_SELL_STOP,out.runtime_price,
      settings.extra_margin_xmm9);
   if(!out.margin_guard_passed)
   {
      out.status=SRP_TESTER_SAR_MARGIN_REJECTED;
      return out.status;
   }
   if(!Srp_HasAccountOrderCapacityManaged())
   {
      out.status=SRP_TESTER_SAR_ORDER_CAPACITY_REJECTED;
      return out.status;
   }

   Srp_SendPendingOrderManaged(
      settings.symbol_9bd28,5,settings.buy_volume_xmm6,
      out.runtime_price,settings.max_slippage_9bf08,
      settings.order_comment,settings.magic_9be18);
   out.order_send_called=true;
   last_sell_timestamp_96098=(int)TimeCurrent();
   out.timestamp_written=last_sell_timestamp_96098;
   out.order_type_code=5;
   out.status=SRP_TESTER_SAR_SELL_STOP_ATTEMPTED;
   return out.status;
}

enum SrpTesterSarRouteStatus
{
   SRP_TESTER_SAR_ROUTE_CALLBACK_COMPLETED=0,
   SRP_TESTER_SAR_ROUTE_POST_SCAN_OPEN,
   SRP_TESTER_SAR_ROUTE_DYNAMIC_SCAN_OPEN
};

struct SrpTesterSarRouteResult
{
   SrpTesterSarRouteStatus status;
   bool callback_completed;
   int next_initial_route;
   SrpPostScanCompositionStatus post_scan_status;
   SrpTesterSarDispatchResult dispatch;
};

SrpTesterSarRouteStatus Srp_CompleteTesterSarRouteAfterDynamicScanManaged(
   CTrade &trade,
   const SrpDynamicPositionScanResult &dynamic_scan,
   const int total_sl_input,
   const double max_loss_input,
   const double lots_input,
   const double lots_limit_factor_8db18,
   const double point,
   const string runtime_symbol,
   const string requested_symbol,
   const int magic,
   const bool hidden_stop_loss,
   const bool hidden_take_profit,
   const bool trade_suppressed,
   const int minimum_distance_points,
   const double order_margin_seed_8da98,
   const double order_mathmod_divisor_8dae8,
   SrpPendingOrderCleanupScratch &pending_scratch,
   SrpPositionEntryCollector &entry_collector,
   const double normalized_volume_xmm6,
   const bool schedule_gate_local_214,
   const uchar day_latch_96168_low_byte,
   const int max_orders_9be88,
   const int trade_direction_9be30,
   const double movement_960a0,
   const double k_8db28,
   const double k2_8db48,
   const int padding_points_9607c,
   const int minimum_distance_points_96164,
   const uchar window_seconds_96078,
   const bool trade_object_available,
   const double point_9bd18,
   const MqlTick &quote,
   const int sar_handle_9bb50,
   const string symbol_9bd28,
   const int magic_9be18,
   const int max_slippage_9bf08,
   const string order_comment,
   int &last_buy_timestamp_960a8,
   int &last_sell_timestamp_96098,
   SrpTesterSarRouteResult &out)
{
   out.status=SRP_TESTER_SAR_ROUTE_POST_SCAN_OPEN;
   out.callback_completed=false;
   out.next_initial_route=0x75CC1;
   out.post_scan_status=SRP_POST_SCAN_DYNAMIC_SCAN_UNRESOLVED;
   out.dispatch.status=SRP_TESTER_SAR_NO_ENTRY;
   out.dispatch.order_type_code=-1;
   out.dispatch.sar_value=0.0;
   out.dispatch.close0=0.0;
   out.dispatch.runtime_price=0.0;
   out.dispatch.remaining_volume=0.0;
   out.dispatch.margin_guard_passed=false;
   out.dispatch.order_send_called=false;
   out.dispatch.timestamp_written=0;

   if(dynamic_scan.status!=SRP_DYNAMIC_SCAN_COMPLETE)
   {
      out.status=SRP_TESTER_SAR_ROUTE_DYNAMIC_SCAN_OPEN;
      return out.status;
   }

   entry_collector.matched_position_count=
      dynamic_scan.matching_position_count;
   entry_collector.step23_successful_close_count=0;
   entry_collector.step24_result=0;

   SrpPostScanCompositionResult post_scan_result;
   out.post_scan_status=Srp_ContinueOnTickAfterDynamicScanManaged(
      trade,dynamic_scan,total_sl_input,max_loss_input,lots_input,
      lots_limit_factor_8db18,point,runtime_symbol,requested_symbol,magic,
      hidden_stop_loss,hidden_take_profit,trade_suppressed,
      minimum_distance_points,pending_scratch,
      post_scan_result);

   if(out.post_scan_status!=SRP_POST_SCAN_ORDER_CONTEXT_READY)
   {
      if(out.post_scan_status==SRP_POST_SCAN_TOTALSL_NOTICE_EXIT ||
         out.post_scan_status==SRP_POST_SCAN_MAXLOSS_NOTICE_EXIT ||
         out.post_scan_status==SRP_POST_SCAN_LOTS_CLOSE_EXIT)
      {
         out.callback_completed=true;
         out.status=SRP_TESTER_SAR_ROUTE_CALLBACK_COMPLETED;
         out.next_initial_route=0x7515B;
      }
      else
      {
         out.status=SRP_TESTER_SAR_ROUTE_POST_SCAN_OPEN;
         out.next_initial_route=0x75E90;
      }
      return out.status;
   }

   SrpTesterSarOrderContextInputs order_settings;
   order_settings.initial_local_2dc_position_count=dynamic_scan.matching_position_count;
   order_settings.minimum_open_price_xmm12=dynamic_scan.minimum_open_price;
   order_settings.maximum_open_price_xmm11=dynamic_scan.maximum_open_price;
   order_settings.expected_magic_9be18=(long)magic;
   order_settings.runtime_symbol_9bd28=runtime_symbol;
   order_settings.point_9bd18=point_9bd18;
   order_settings.movement_960a0=movement_960a0;
   order_settings.last_buy_timestamp_960a8=last_buy_timestamp_960a8;
   order_settings.last_sell_timestamp_96098=last_sell_timestamp_96098;
   order_settings.cooldown_window_96078=window_seconds_96078;
   order_settings.minimum_distance_points_96164=minimum_distance_points_96164;
   order_settings.trade_object_available=trade_object_available;
   SrpTesterSarOrderContextResult orders;
   if(Srp_RunTesterSarOrderContextManaged(trade,order_settings,pending_scratch,orders)
      !=SRP_TESTER_SAR_ORDER_CONTEXT_READY)
   {
      out.status=SRP_TESTER_SAR_ROUTE_POST_SCAN_OPEN;
      out.next_initial_route=orders.fatal_initial_route;
      return out.status;
   }
   entry_collector.matched_order_count=orders.matching_order_count;
   entry_collector.extra_margin=orders.extra_margin_xmm9;

   SrpTesterSarDispatchInputs dispatch_settings;
   dispatch_settings.branch_index_2dc=
      Srp_PositionEntryBranchIndexManaged(entry_collector);
   dispatch_settings.max_orders_9be88=max_orders_9be88;
   dispatch_settings.schedule_gate_local_214=schedule_gate_local_214;
   dispatch_settings.day_latch_96168_low_byte=day_latch_96168_low_byte;
   dispatch_settings.trade_direction_9be30=trade_direction_9be30;
   dispatch_settings.movement_960a0=movement_960a0;
   dispatch_settings.k_8db28=k_8db28;
   dispatch_settings.k2_8db48=k2_8db48;
   dispatch_settings.point_9bd18=point_9bd18;
   dispatch_settings.padding_points_9607c=padding_points_9607c;
   dispatch_settings.minimum_distance_points_96164=
      minimum_distance_points_96164;
   dispatch_settings.buy_volume_xmm6=normalized_volume_xmm6;
   dispatch_settings.extra_margin_xmm9=entry_collector.extra_margin;
   dispatch_settings.minimum_open_price_xmm12=
      orders.minimum_open_price_xmm12;
   dispatch_settings.maximum_open_price_xmm11=
      orders.maximum_open_price_xmm11;
   dispatch_settings.quote=quote;
   dispatch_settings.sar_handle_9bb50=sar_handle_9bb50;
   dispatch_settings.symbol_9bd28=symbol_9bd28;
   dispatch_settings.magic_9be18=magic_9be18;
   dispatch_settings.max_slippage_9bf08=max_slippage_9bf08;
   dispatch_settings.order_comment=order_comment;

   Srp_DispatchTesterSarEntryManaged(
      dispatch_settings,last_buy_timestamp_960a8,last_sell_timestamp_96098,
      out.dispatch);
   out.callback_completed=true;
   out.status=SRP_TESTER_SAR_ROUTE_CALLBACK_COMPLETED;
   out.next_initial_route=0x7515B;
   return out.status;
}

#endif

#endif // SRP_CLEAN_ONTICK_DISPATCH_MQH
