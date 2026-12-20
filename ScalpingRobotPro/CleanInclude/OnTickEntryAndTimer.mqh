//+------------------------------------------------------------------+
//| OnTickEntryAndTimer.mqh                                          |
//| 模块：持仓上下文、风控、新闻与面板更新                                            |
//+------------------------------------------------------------------+
/// @file OnTickEntryAndTimer.mqh
/// @brief 包含持仓上下文采集、波动确认、平仓与隐藏对象、账户风控、交易统计、新闻日历、外部 AI 过滤及面板刷新。
/// @note 无损提取自 SRP_ONTICK_ENTRY_COMPOSITION_MQH。
#ifndef SRP_CLEAN_ONTICK_ENTRY_TIMER_MQH
#define SRP_CLEAN_ONTICK_ENTRY_TIMER_MQH

#ifndef SRP_ONTICK_ENTRY_COMPOSITION_MQH
#define SRP_ONTICK_ENTRY_COMPOSITION_MQH

#ifndef SRP_POSITION_ENTRY_CONTEXT_MQH
#define SRP_POSITION_ENTRY_CONTEXT_MQH

#include <Trade/PositionInfo.mqh>

struct SrpPositionEntryRuntimeTerms
{
   double denominator_volume;
   double numerator_volume;
   double open_price;
};

struct SrpPositionEntryCollector
{
   int    matched_position_count;
   double position_volume_sum;              
   double weighted_open_price_sum;          
   double weighted_average_open_price;                                     
   double largest_position_volume;                                               
   int    matched_order_count;
   int    step23_successful_close_count;
   int    step24_result;
   double extra_margin;                      
   string order_symbol_read_before_margin;

   int    matching_pending_order_mode;

   double matching_order_min_price;
   double matching_order_max_price;
};

void Srp_ResetPositionEntryCollector(
   SrpPositionEntryCollector &collector)
{
   collector.matched_position_count=0;
   collector.position_volume_sum=0.0;
   collector.weighted_open_price_sum=0.0;
   collector.weighted_average_open_price=0.0;
   collector.largest_position_volume=0.0;
   collector.matched_order_count=0;
   collector.step23_successful_close_count=0;
   collector.step24_result=0;
   collector.extra_margin=0.0;
   collector.order_symbol_read_before_margin="";
   collector.matching_pending_order_mode=0;
   collector.matching_order_min_price=0.0;
   collector.matching_order_max_price=0.0;
}

void Srp_CopyPositionEntryCollectorManaged(
   const SrpPositionEntryCollector &source,
   SrpPositionEntryCollector &target)
{
   target.matched_position_count=source.matched_position_count;
   target.position_volume_sum=source.position_volume_sum;
   target.weighted_open_price_sum=source.weighted_open_price_sum;
   target.weighted_average_open_price=source.weighted_average_open_price;
   target.largest_position_volume=source.largest_position_volume;
   target.matched_order_count=source.matched_order_count;
   target.step23_successful_close_count=source.step23_successful_close_count;
   target.step24_result=source.step24_result;
   target.extra_margin=source.extra_margin;
   target.order_symbol_read_before_margin=source.order_symbol_read_before_margin;
   target.matching_pending_order_mode=source.matching_pending_order_mode;
   target.matching_order_min_price=source.matching_order_min_price;
   target.matching_order_max_price=source.matching_order_max_price;
}

bool Srp_MatchesCurrentPositionEntryContextManaged(
   const string current_symbol,
   const long expected_magic)
{
   if(PositionGetString(POSITION_SYMBOL)!=current_symbol)
      return false;
   if(PositionGetInteger(POSITION_MAGIC)!=expected_magic)
      return false;
   return true;
}

void Srp_ReadCurrentPositionRuntimeTermsManaged(
    CPositionInfo *position,
   SrpPositionEntryCollector &collector,
   SrpPositionEntryRuntimeTerms &terms)
{
   terms.denominator_volume=0.0;
   terms.numerator_volume=0.0;
   terms.open_price=0.0;

   terms.denominator_volume=position.Volume();                         
   collector.position_volume_sum+=terms.denominator_volume;                       

   terms.numerator_volume=position.Volume();                         

   terms.open_price=position.PriceOpen();                         
}

void Srp_CommitCurrentPositionRuntimeManaged(
   SrpPositionEntryCollector &collector,
   const SrpPositionEntryRuntimeTerms &terms)
{
   collector.matched_position_count++;
   collector.weighted_open_price_sum+=terms.numerator_volume*terms.open_price;
}

double Srp_FinalizeInitialPositionRuntimeManaged(
   SrpPositionEntryCollector &collector)
{
   if(collector.position_volume_sum!=0.0)
      collector.weighted_average_open_price=collector.weighted_open_price_sum/
                                  collector.position_volume_sum;
   else
      collector.weighted_average_open_price=0.0;
   return collector.weighted_average_open_price;
}

int Srp_PositionEntryBranchIndexManaged(
   const SrpPositionEntryCollector &collector)
{
   const int close_sum=(int)((uint)collector.step23_successful_close_count+
                             (uint)collector.step24_result);
   const int close_adjustment=(close_sum>0 ?
                               collector.step23_successful_close_count : 0);
   return (int)((uint)collector.matched_position_count-
                (uint)close_adjustment+
                (uint)collector.matched_order_count);
}

void Srp_CollectCurrentOrderEntryContextManaged(
   const string current_symbol,
   const long expected_magic,
   const double margin_seed,
   const double mathmod_divisor,
   SrpPositionEntryCollector &collector)
{
   collector.extra_margin=margin_seed;
   collector.matched_order_count=0;

   const int total=OrdersTotal();
   for(int index=total-1;index>=0;index--)
   {

      OrderGetTicket(index);

      const double property9=OrderGetDouble((ENUM_ORDER_PROPERTY_DOUBLE)9);
      const double property8=OrderGetDouble((ENUM_ORDER_PROPERTY_DOUBLE)8);
      collector.order_symbol_read_before_margin=
         OrderGetString((ENUM_ORDER_PROPERTY_STRING)0);
      const long property4=OrderGetInteger((ENUM_ORDER_PROPERTY_INTEGER)4);
      const int margin_action=(int)MathMod((double)property4,mathmod_divisor);

      double margin_output=0.0;

      const bool ignored_order_calc_margin_result=
         OrderCalcMargin((ENUM_ORDER_TYPE)margin_action,
                         collector.order_symbol_read_before_margin,
                         property8,property9,margin_output);
      collector.extra_margin+=margin_output;

      if(OrderGetInteger((ENUM_ORDER_PROPERTY_INTEGER)15)==expected_magic)
      {
         const string symbol_after_margin=
            OrderGetString((ENUM_ORDER_PROPERTY_STRING)0);
         if(symbol_after_margin==current_symbol)
         {
            collector.matched_order_count++;
            const long matched_type=OrderGetInteger(
               (ENUM_ORDER_PROPERTY_INTEGER)4);
            const double side_gate_price=OrderGetDouble(
               (ENUM_ORDER_PROPERTY_DOUBLE)9);
            if(matched_type<=5)
            {

               if(collector.matching_order_min_price==0.0 ||
                  side_gate_price<collector.matching_order_min_price)
                  collector.matching_order_min_price=side_gate_price;

               if(side_gate_price>collector.matching_order_max_price)
                  collector.matching_order_max_price=side_gate_price;

               if(matched_type==4)
                  collector.matching_pending_order_mode=1;
               else if(matched_type==5)
                  collector.matching_pending_order_mode=-1;
            }
         }
      }
   }
}

double Srp_EntryRuntimeFromLargestVolumeManaged(
   const SrpPositionEntryCollector &collector)
{

   return collector.largest_position_volume;
}

#endif
#ifndef SRP_VOLATILITY_CONFIRMATION_MQH
#define SRP_VOLATILITY_CONFIRMATION_MQH

struct SrpVolatilityConfirmationState
{
   int side;
   long started_seconds;
   double base_price;
};

enum SrpVolatilityConfirmationResult
{
   SRP_VOLATILITY_NOT_PENDING=0,
   SRP_VOLATILITY_STILL_WAITING,
   SRP_VOLATILITY_DEVIATION_REJECTED,
   SRP_VOLATILITY_ENTRY_PATH_CALLED,
   SRP_VOLATILITY_CONSUMED_ZERO_STATE
};

double Srp_AbsoluteDifferenceManaged(const double first,const double second)
{
   SrpVolumeDoubleBits value;
   value.value=first-second;
   value.bits=value.bits&0x7fffffffffffffff;
   return value.value;
}

void Srp_ArmVolatilityConfirmationManaged(
   const bool buy,const MqlTick &quote,SrpVolatilityConfirmationState &state)
{

   state.base_price=(buy ? quote.ask : quote.bid);
   const long now=(long)TimeCurrent();
   state.side=(buy ? 1 : -1);
   state.started_seconds=now;
   if(buy)
      Print("Buy signal detected  - wait for Volatility confirmation");
   else
      Print("Sell signal detected  - wait for Volatility confirmation");
}

SrpVolatilityConfirmationResult Srp_HandleVolatilityConfirmationManaged(
   const bool enabled,const int matched_position_count,
   const int wait_seconds,const int max_deviation_points,
   const SrpEntryOrderInputs &entry_context,
   SrpVolatilityConfirmationState &state,int &last_processed_state)
{
   if(!enabled || matched_position_count!=0 || state.side==0)
      return SRP_VOLATILITY_NOT_PENDING;

   const long now=(long)TimeCurrent();
   const long deadline=state.started_seconds+(long)wait_seconds;
   if(now<deadline)
   {

      last_processed_state=entry_context.state_value;
      return SRP_VOLATILITY_STILL_WAITING;
   }

   SrpVolatilityConfirmationResult outcome=SRP_VOLATILITY_CONSUMED_ZERO_STATE;
   if(state.side>0 || state.side<0)
   {
      const bool buy=(state.side>0);
      const double quote=(buy ? entry_context.quote.ask : entry_context.quote.bid);
      const double difference=Srp_AbsoluteDifferenceManaged(state.base_price,quote);
      const double limit=(double)max_deviation_points*entry_context.point;

      if(limit>=difference)
      {
         SrpEntryOrderInputs pending_context=entry_context;
         pending_context.branch_index=0;                                        
         const SrpEntryOrderPathResult ignored_path_result=
            Srp_RunEntryOrderPathManaged(buy,pending_context,last_processed_state);
         outcome=SRP_VOLATILITY_ENTRY_PATH_CALLED;
      }
      else
      {
         if(buy)
            Print("Volatility filter blocked new Buy trade - unstable market");
         else
            Print("Volatility filter blocked new Sell trade - unstable market");
         outcome=SRP_VOLATILITY_DEVIATION_REJECTED;
      }
   }

   state.side=0;
   state.started_seconds=0;
   state.base_price=0.0;
   last_processed_state=entry_context.state_value;
   return outcome;
}

#endif
#ifndef SRP_ONTICK_ACCOUNT_GUARD_MQH
#define SRP_ONTICK_ACCOUNT_GUARD_MQH

#ifndef SRP_POSITION_CLEANUP_MQH
#define SRP_POSITION_CLEANUP_MQH

#ifndef SRP_POSITION_CLOSE_MQH
#define SRP_POSITION_CLOSE_MQH

#include <Trade/Trade.mqh>

bool Srp_PositionClose(CTrade &trade, const ulong ticket)
{
   return trade.PositionClose(ticket);
}

#endif
#ifndef SRP_HIDDEN_OBJECT_HELPERS_MQH
#define SRP_HIDDEN_OBJECT_HELPERS_MQH

void Srp_HiddenDeleteObjects(const ulong value,
                             const bool hidden_stop_loss,
                             const bool hidden_take_profit)
{

   const string value_text=IntegerToString((long)value,0,32);

   if(hidden_stop_loss)
   {
      const string hsl_name="#ORD_"+value_text+"_sl";
      ObjectDelete(ChartID(),hsl_name);
   }

   if(hidden_take_profit)
   {
      const string htp_name="#ORD_"+value_text+"_tp";
      ObjectDelete(ChartID(),htp_name);
   }
}

bool Srp_HiddenTesterDistanceGate(const string symbol,
                                  const ENUM_POSITION_TYPE side,
                                  const double sl,
                                  const double tp,
                                  const int stop_threshold_T)
{
   if(!MQLInfoInteger(MQL_TESTER))
      return true;

   const double point=SymbolInfoDouble(symbol,SYMBOL_POINT);
   MqlTick tick;

   SymbolInfoTick(symbol,tick);

   const double spread_pad=20.0*point;
   const double stop_distance=(double)stop_threshold_T*point;
   if(side==POSITION_TYPE_BUY)
   {
      if(sl!=0.0)
      {
         const double gap=(tick.ask-spread_pad)-sl;
         if(stop_distance>=gap)
            return false;
      }
      if(tp!=0.0)
      {
         const double gap=(tp-spread_pad)-tick.ask;
         if(stop_distance>=gap)
            return false;
      }
      return true;
   }
   if(side==POSITION_TYPE_SELL)
   {
      if(sl!=0.0)
      {
         const double gap=(sl-tick.bid)-spread_pad;
         if(stop_distance>=gap)
            return false;
      }
      if(tp!=0.0)
      {
         const double gap=(tick.bid-tp)-spread_pad;
         if(stop_distance>=gap)
            return false;
      }
      return true;
   }

   return true;
}

double Srp_HiddenNormalizePriceManaged(const double price,const int digits)
{
   const long cvtt_min=-9223372036854775807-1;
   const long whole=(long)price;
   if(whole==cvtt_min)
      return price;

   const double integer_part=(double)whole;
   const double fractional_part=price-integer_part;
   const int scale_index=(digits>=0 && digits<12 ? digits : 11);
   const double scale_table[12]={1.0,10.0,100.0,1000.0,10000.0,100000.0,
                                 1000000.0,10000000.0,100000000.0,
                                 1000000000.0,10000000000.0,100000000000.0};
   const double scale=scale_table[scale_index];
   const double bias=(price>0.0 ? 0.5000001 : -0.5000001);
   const long truncated=(long)(fractional_part*scale+bias);
   return (double)truncated/scale+integer_part;
}

double Srp_HiddenNormalizeStoredPriceWithSymbolManaged(
   const double price,string symbol="")
{
   if(symbol=="")
      symbol=_Symbol;
   const int digits=(int)SymbolInfoInteger(symbol,SYMBOL_DIGITS);
   return Srp_HiddenNormalizePriceManaged(price,digits);
}

void Srp_HiddenStoreObjectValue(const string symbol,
                                string &suffix,
                                const ulong ticket,
                                const double price,
                                const long flag)
{
   suffix="#ORD_"+IntegerToString((long)ticket,0,32)+"_"+suffix;

   const long chart_id=ChartID();
   const int found=ObjectFind(chart_id,suffix);
   if(found<0)
   {
      ObjectCreate(chart_id,suffix,OBJ_HLINE,0,0,0.0);

   ObjectSetInteger(chart_id,suffix,(ENUM_OBJECT_PROPERTY_INTEGER)4,0);
   ObjectSetInteger(chart_id,suffix,(ENUM_OBJECT_PROPERTY_INTEGER)2,1);

   uint prop0=(uint)flag;
   if(symbol!=_Symbol)
      prop0|=(uint)0xFFFFFFFF;
   ObjectSetInteger(chart_id,suffix,(ENUM_OBJECT_PROPERTY_INTEGER)0,(long)prop0);

   ObjectSetInteger(chart_id,suffix,(ENUM_OBJECT_PROPERTY_INTEGER)1,1);

   ObjectSetString(chart_id,suffix,(ENUM_OBJECT_PROPERTY_STRING)6,IntegerToString((long)ticket,0,32));
   }

   ObjectSetDouble(chart_id,suffix,(ENUM_OBJECT_PROPERTY_DOUBLE)9,
                   Srp_HiddenNormalizeStoredPriceWithSymbolManaged(price));
}

#endif

uint Srp_CloseMatchingPositionsNormalManaged(
   CTrade &trade,
   const string runtime_symbol,
   const string requested_symbol,
   const int magic,
   const bool hidden_stop_loss,
   const bool hidden_take_profit)
{
   uint successful_local_closes=0;
   const int total=PositionsTotal();
   const long extended_magic=(long)magic;
   for(int index=total-1;index>=0;--index)
   {
      const ulong indexed_ticket=PositionGetTicket(index);
      if(indexed_ticket==0)
         continue;

      if(PositionGetInteger(POSITION_MAGIC)!=extended_magic)
         continue;
      const string selected_symbol=PositionGetString(POSITION_SYMBOL);
      if(selected_symbol!=runtime_symbol && requested_symbol!="")
         continue;

      ResetLastError();

      const ulong cleanup_ticket=(ulong)PositionGetInteger(POSITION_TICKET);
      const ulong close_ticket=(ulong)PositionGetInteger(POSITION_TICKET);
      const bool locally_closed=Srp_PositionClose(trade,close_ticket);
      if(locally_closed)
      {
         successful_local_closes++;
         Srp_HiddenDeleteObjects(cleanup_ticket,hidden_stop_loss,
                                 hidden_take_profit);
      }
      else
      {

         const int close_error=GetLastError();
         const ulong failed_ticket=(ulong)PositionGetInteger(POSITION_TICKET);
         const string message=requested_symbol+" Error closing order #"+
            IntegerToString((long)failed_ticket,0,32)+": ";
         Print(message,close_error);
      }
   }
   return successful_local_closes;
}

#endif
#ifndef SRP_PENDING_ORDER_CLEANUP_MQH
#define SRP_PENDING_ORDER_CLEANUP_MQH

#include <Trade/Trade.mqh>

struct SrpPendingOrderCleanupScratch
{
   int   global_9bd10;
   ulong global_9bd80;
   uchar global_9bd88;
};

int Srp_CleanupPendingOrdersManaged(
   CTrade &trade,
   const string requested_symbol,
   const int magic,
   const int selector_mode,
   const bool trade_suppressed,
   const int minimum_distance_points,
   SrpPendingOrderCleanupScratch &scratch)
{
   int deleted_count=0;
   const int total=OrdersTotal();

   for(int index=total-1;index>=0;--index)
   {
      const ulong indexed_ticket=OrderGetTicket(index);
      if(indexed_ticket==0)
         continue;

      if(OrderGetInteger((ENUM_ORDER_PROPERTY_INTEGER)15)!=(long)magic)
         continue;

      const string first_order_symbol=
         OrderGetString((ENUM_ORDER_PROPERTY_STRING)0);
      if(first_order_symbol!=_Symbol && requested_symbol!="")
         continue;

      bool compare_type_to_mode=(selector_mode>-1);
      if(!compare_type_to_mode)
         compare_type_to_mode=
            (OrderGetInteger((ENUM_ORDER_PROPERTY_INTEGER)4)<2);
      if(!compare_type_to_mode)
         compare_type_to_mode=
            (OrderGetInteger((ENUM_ORDER_PROPERTY_INTEGER)4)>7);
      if(compare_type_to_mode &&
         OrderGetInteger((ENUM_ORDER_PROPERTY_INTEGER)4)!=(long)selector_mode)
         continue;

      if(OrderGetInteger((ENUM_ORDER_PROPERTY_INTEGER)23)>3)
         continue;
      if(OrderGetInteger((ENUM_ORDER_PROPERTY_INTEGER)14)!=1)
         continue;

      ResetLastError();

      const double order_price=OrderGetDouble(
         (ENUM_ORDER_PROPERTY_DOUBLE)9);
      const long type_for_price=OrderGetInteger(
         (ENUM_ORDER_PROPERTY_INTEGER)4);
      const string price_query_symbol=
         OrderGetString((ENUM_ORDER_PROPERTY_STRING)0);

      MqlTick tick;
      SymbolInfoTick(price_query_symbol,tick);                              
      const double symbol_point=SymbolInfoDouble(
         price_query_symbol,(ENUM_SYMBOL_INFO_DOUBLE)16);
      const bool in_tester=(MQLInfoInteger((ENUM_MQL_INFO_INTEGER)6)!=0);

      double tester_padding=0.0;
      if(in_tester)
      {

         tester_padding=symbol_point*20.0+0.0;
      }

      bool reaches_delete=true;
      const int order_type_low32=(int)type_for_price;
      double gap=0.0;
      switch(order_type_low32)
      {
         case 2:

            gap=tick.ask-order_price;
            gap=gap-tester_padding;
            break;
         case 3:

            gap=order_price-tick.bid;
            gap=gap-tester_padding;
            break;
         case 4:

            gap=order_price-tick.ask;
            gap=gap-tester_padding;
            break;
         case 5:

            gap=tick.bid-order_price;
            gap=gap-tester_padding;
            break;
         default:

            reaches_delete=true;
            break;
      }

      if(order_type_low32>=2 && order_type_low32<=5)
      {
         const double minimum_gap=
            (double)minimum_distance_points*symbol_point;

         if(minimum_gap>=gap)
            reaches_delete=false;
      }

      if(!reaches_delete)
         continue;

      if(trade.OrderDelete(indexed_ticket))
         ++deleted_count;
   }

   return deleted_count;
}

#endif

enum SrpAccountGuardResult
{
   SRP_ACCOUNT_GUARD_CONTINUE=0,
   SRP_ACCOUNT_GUARD_CLOSE_REQUIRED,
   SRP_ACCOUNT_GUARD_LATCHED_TESTER_EXIT,
   SRP_ACCOUNT_GUARD_LATCHED_LIVE_REMOVE
};

SrpAccountGuardResult Srp_CheckAccountGuardManaged(const bool stopout_latch)
{
   const bool tester=(MQLInfoInteger((ENUM_MQL_INFO_INTEGER)6)!=0);
   if(stopout_latch)
      return tester ? SRP_ACCOUNT_GUARD_LATCHED_TESTER_EXIT
                    : SRP_ACCOUNT_GUARD_LATCHED_LIVE_REMOVE;

   const double allowance=tester ? 10.0 : 0.0;
   const long mode=AccountInfoInteger((ENUM_ACCOUNT_INFO_INTEGER)44);
   if(mode!=0)
   {
      const double value42=AccountInfoDouble((ENUM_ACCOUNT_INFO_DOUBLE)42);
      const double reduced=value42-allowance;
      const double limit46=AccountInfoDouble((ENUM_ACCOUNT_INFO_DOUBLE)46);
      return limit46>=reduced ? SRP_ACCOUNT_GUARD_CLOSE_REQUIRED
                              : SRP_ACCOUNT_GUARD_CONTINUE;
   }

   const double value41=AccountInfoDouble((ENUM_ACCOUNT_INFO_DOUBLE)41);

   if(value41==0.0)
      return SRP_ACCOUNT_GUARD_CONTINUE;
   const double value40=AccountInfoDouble((ENUM_ACCOUNT_INFO_DOUBLE)40);
   double metric=value40/value41;
   metric=metric*100.0;
   metric=metric-allowance;
   const double limit46=AccountInfoDouble((ENUM_ACCOUNT_INFO_DOUBLE)46);
   return limit46>=metric ? SRP_ACCOUNT_GUARD_CLOSE_REQUIRED
                         : SRP_ACCOUNT_GUARD_CONTINUE;
}

void Srp_ApplyAccountGuardCloseManaged(
   CTrade &trade,
   const string runtime_symbol,
   const int magic,
   const bool hidden_stop_loss,
   const bool hidden_take_profit,
   const bool trade_suppressed,
   const int minimum_distance_points,
   SrpPendingOrderCleanupScratch &scratch,
   bool &stopout_latch)
{
   Srp_CloseMatchingPositionsNormalManaged(
      trade,runtime_symbol,runtime_symbol,magic,
      hidden_stop_loss,hidden_take_profit);
   Srp_CleanupPendingOrdersManaged(
      trade,runtime_symbol,magic,-1,trade_suppressed,
      minimum_distance_points,scratch);
   Print("STOPOUT");
   stopout_latch=true;
}

SrpAccountGuardResult Srp_ProcessAccountGuardManaged(
   CTrade &trade,
   const string runtime_symbol,
   const int magic,
   const bool hidden_stop_loss,
   const bool hidden_take_profit,
   const bool trade_suppressed,
   const int minimum_distance_points,
   SrpPendingOrderCleanupScratch &scratch,
   bool &stopout_latch)
{
   const bool latch_snapshot=stopout_latch;
   const SrpAccountGuardResult outcome=
      Srp_CheckAccountGuardManaged(latch_snapshot);
   if(outcome==SRP_ACCOUNT_GUARD_LATCHED_LIVE_REMOVE)
   {
      Print("Stopout blocked trading - expert will be removed");
      ExpertRemove();
   }
   else if(outcome==SRP_ACCOUNT_GUARD_CLOSE_REQUIRED)
   {
      Srp_ApplyAccountGuardCloseManaged(
         trade,runtime_symbol,magic,hidden_stop_loss,hidden_take_profit,
         trade_suppressed,minimum_distance_points,scratch,stopout_latch);
   }
   return outcome;
}

#endif
#ifndef SRP_TIMER_ORCHESTRATOR_MQH
#define SRP_TIMER_ORCHESTRATOR_MQH

#include <Trade/Trade.mqh>
#ifndef SRP_TRADE_STATISTICS_MQH
#define SRP_TRADE_STATISTICS_MQH

enum SrpTradeStatisticsResult
{
   SRP_TRADE_STATISTICS_COMPLETED=0,
   SRP_TRADE_STATISTICS_DIVISION_FATAL_PATH
};

struct SrpTradeStatisticsValues
{
   double closed_deal_cash_total;
   double rounded_point_total;
   int    matching_entry_deal_count;
};

int Srp_TradeStatisticsRoundToInt32Managed(const double value)
{

   const double rounded=Srp_RoundVolumeUnitsManaged(value);
   if(!MathIsValidNumber(rounded))
      return (int)0x80000000;

   if(rounded < -2147483648.0 || rounded >= 2147483648.0)
      return (int)0x80000000;
   return (int)rounded;
}

int Srp_TradeStatisticsRaiseZeroManaged(const double zero_divisor)
{
   int source[2],opaque[2];
   source[0]=7;
   source[1]=(int)zero_divisor;
   ArrayCopy(opaque,source,0,0,2);
   return opaque[0]/opaque[1];
}

double Srp_TradeStatisticsPointCashFactorManaged(
   const double property_27,const double property_16,const double property_26)
{
   double factor=1.0;
   if(property_27!=0.0 && property_16!=0.0 && property_26!=0.0)
   {
      const double tick_size_in_points=property_27/property_16;
      if(tick_size_in_points==0.0)
         return (double)Srp_TradeStatisticsRaiseZeroManaged(tick_size_in_points);
      factor=property_26/tick_size_in_points;
      if(factor==0.0)
         return (double)Srp_TradeStatisticsRaiseZeroManaged(factor);
   }
   return factor;
}

SrpTradeStatisticsResult Srp_ComputeTradeStatisticsManaged(
   const int magic,
   SrpTradeStatisticsValues &out)
{
   out.closed_deal_cash_total=0.0;
   out.rounded_point_total=0.0;
   out.matching_entry_deal_count=0;

   const datetime date_source=TimeCurrent();
   const string date_text=TimeToString(date_source,TIME_DATE);
   const datetime start_of_today=StringToTime(date_text);
   const datetime selection_end=TimeCurrent();
   HistorySelect(start_of_today,selection_end);                         

   const int total=HistoryDealsTotal();
   for(int index=total-1;index>=0;--index)
   {
      const ulong ticket=HistoryDealGetTicket(index);

      if(HistoryDealGetString(ticket,DEAL_SYMBOL)!=_Symbol)
         continue;
      if(HistoryDealGetInteger(ticket,DEAL_MAGIC)!=(long)magic)
         continue;

      const long entry=HistoryDealGetInteger(ticket,DEAL_ENTRY);
      if(entry!=DEAL_ENTRY_OUT)
      {

         if(HistoryDealGetInteger(ticket,DEAL_ENTRY)==DEAL_ENTRY_IN)
            out.matching_entry_deal_count=(int)(
               (uint)out.matching_entry_deal_count+1U);
         continue;
      }

      const double deal_profit=HistoryDealGetDouble(ticket,DEAL_PROFIT);
      const double deal_swap=HistoryDealGetDouble(ticket,DEAL_SWAP);
      const double deal_commission=HistoryDealGetDouble(ticket,DEAL_COMMISSION);

      const double property_27=SymbolInfoDouble(
         NULL,(ENUM_SYMBOL_INFO_DOUBLE)27);
      const double property_16=SymbolInfoDouble(
         NULL,(ENUM_SYMBOL_INFO_DOUBLE)16);
      const double property_26=SymbolInfoDouble(
         NULL,SYMBOL_TRADE_TICK_VALUE);

      const double point_cash_factor=Srp_TradeStatisticsPointCashFactorManaged(
         property_27,property_16,property_26);

      const double deal_volume=HistoryDealGetDouble(ticket,DEAL_VOLUME);
      if(deal_volume==0.0)
         continue;

      const double profit_plus_swap=deal_profit+deal_swap;
      const double doubled_commission=deal_commission+deal_commission;
      const double closed_cash=profit_plus_swap+doubled_commission;

      double deal_points=closed_cash/point_cash_factor;
      deal_points=deal_points/deal_volume;
      const int rounded_points=
         Srp_TradeStatisticsRoundToInt32Managed(deal_points);

      out.closed_deal_cash_total=
         out.closed_deal_cash_total+closed_cash;
      out.rounded_point_total=
         out.rounded_point_total+(double)rounded_points;
   }

   return SRP_TRADE_STATISTICS_COMPLETED;
}

#endif
#ifndef SRP_NEWS_WINDOW_POLICY_MQH
#define SRP_NEWS_WINDOW_POLICY_MQH

#ifndef SRP_NEWS_CALENDAR_MQH
#define SRP_NEWS_CALENDAR_MQH

struct SrpCalendarEventManaged
{
   string title;
   string country;
   string date_text;
   string time_text;
   string impact_text;
   string forecast;
   string previous;
   datetime event_time;
   int minutes_from_gmt;
   double impact_code;

   long event_seconds_minus_init_time_offset;
};

// Track news events and their blocking windows.
struct SrpNewsCalendarStateManaged
{
   SrpCalendarEventManaged events[200];
   SrpCalendarEventManaged display_events[10];
   int event_count;
   int display_count;
};

enum SrpNewsCalendarResult
{
   SRP_NEWS_CALENDAR_COMPLETED=0,
   SRP_NEWS_CALENDAR_SUPPRESSED_BY_IS_STOPPED,
   SRP_NEWS_CALENDAR_CAPACITY_FATAL_PATH
};

void Srp_ClearCalendarEventManaged(SrpCalendarEventManaged &event)
{
   event.title="";
   event.country="";
   event.date_text="";
   event.time_text="";
   event.impact_text="";
   event.forecast="";
   event.previous="";
   event.event_time=0;
   event.minutes_from_gmt=0;
   event.impact_code=0.0;
   event.event_seconds_minus_init_time_offset=0;
}

bool Srp_ExtractCalendarFieldManaged(const string body,
                                      const string open_tag,
                                      const string close_tag,
                                      int &search_from,
                                      string &value)
{
   value="";
   const int open_at=StringFind(body,open_tag,search_from);
   if(open_at<0)
      return false;
   const int value_at=open_at+StringLen(open_tag);
   search_from=value_at;
   const int close_at=StringFind(body,close_tag,value_at);
   if(close_at<=value_at)
      return false;
   value=StringSubstr(body,value_at,close_at-value_at);
   return true;
}

string Srp_RemoveCalendarMarkupManaged(string value)
{

   StringReplace(value,"<![CDATA[","");
   StringReplace(value,"]]>","");
   return value;
}

string Srp_CalendarNormalizedDateTimeManaged(const string date_text,
                                              const string time_text)
{

   const int first_dash=StringFind(date_text,"-");
   StringFind(date_text,"-",first_dash+1);
   const string month=StringSubstr(date_text,0,2);
   const string day=StringSubstr(date_text,3,2);
   const string year=StringSubstr(date_text,6,4);
   const int colon=StringFind(time_text,":");
   const string hour_text=StringSubstr(time_text,0,colon);
   const string minute_text=StringSubstr(time_text,colon+1,2);
   const string suffix=StringSubstr(time_text,StringLen(time_text)-2);
   long hour=StringToInteger(hour_text);

   if((suffix=="pm" || suffix=="PM") && hour!=12)
      hour=(long)((ulong)hour+(ulong)12);
   if((suffix=="am" || suffix=="AM") && hour==12)
      hour=0;
   const string hour_prefix=(hour<=9 ? "0" : "");
   string normalized="";

   StringConcatenate(normalized,year,".",month,".",day," ",hour_prefix,
                     hour,":",minute_text);
   return normalized;
}

datetime Srp_CalendarDateTimeManaged(const string date_text,
                                     const string time_text)
{

   return StringToTime(Srp_CalendarNormalizedDateTimeManaged(date_text,
                                                               time_text));
}

int Srp_CalendarSubtractInt32Managed(const long left,
                                      const long right)
{

   const uint difference=(uint)left-(uint)right;
   return (int)difference;
}

bool Srp_CalendarCountrySelectedManaged(const string country,
                                         const bool report_usd,
                                         const bool report_eur)
{

   return ((report_usd && country=="USD")
           || (report_eur && country=="EUR"));
}

bool Srp_CalendarTimeSpecialAllowedManaged(const string time_text,
                                            const string impact_text)
{

   if(time_text=="Tentative")
      return false;
   if(time_text=="All Day" && impact_text!="Holiday")
      return false;
   if(time_text=="")
      return false;
   return true;
}

double Srp_CalendarImpactCodeManaged(const string impact)
{

   if(impact=="High")
      return 3.0;
   if(impact=="Medium")
      return 2.0;
   if(impact=="Low")
      return 1.0;
   if(impact=="Holiday")
      return 4.0;
   return 0.0;
}

bool Srp_CalendarImpactSelectedManaged(const string impact,
                                        const bool high_category_mode)
{

   if(high_category_mode)
      return (impact!="Medium" && impact!="Low");
   return (impact!="High" && impact!="Medium" && impact!="Low");
}

SrpNewsCalendarResult Srp_ParseNewsCalendarManaged(
   const string xml,
   const bool report_usd,
   const bool report_eur,
   const bool high_category_mode,
   const bool include_speaks_titles,
   const int cached_past_window_limit,
   const int time_offset_seconds_9b9e4,
   SrpNewsCalendarStateManaged &state)
{
   state.event_count=0;
   state.display_count=0;
   for(int i=0;i<200;i++)
      Srp_ClearCalendarEventManaged(state.events[i]);
   for(int i=0;i<10;i++)
   {

      state.display_events[i].date_text="";
      state.display_events[i].time_text="";
      state.display_events[i].event_time=0;
      state.display_events[i].minutes_from_gmt=0;
      state.display_events[i].impact_code=0.0;
      state.display_events[i].event_seconds_minus_init_time_offset=0;
   }

   if(IsStopped())
      return SRP_NEWS_CALENDAR_SUPPRESSED_BY_IS_STOPPED;

   const string open_event="<event>";
   const string close_event="</event>";
   const string open_tags[7]={
      "<title>","<country>","<date><![CDATA[","<time><![CDATA[",
      "<impact><![CDATA[","<forecast><![CDATA[","<previous><![CDATA["};
   const string close_tags[7]={
      "</title>","</country>","]]></date>","]]></time>",
      "]]></impact>","]]></forecast>","]]></previous>"};

   int cursor=0;
   while(true)
   {

      if(IsStopped())
         break;
      const int event_start=StringFind(xml,open_event,cursor);
      if(event_start<0)
         break;
      const int body_start=event_start+StringLen(open_event);
      const int event_end=StringFind(xml,close_event,body_start);
      if(event_end<0)
         break;
      cursor=event_end+StringLen(close_event);
      const string body=StringSubstr(xml,body_start,event_end-body_start);

      if(state.event_count>=200)
         return (SrpNewsCalendarResult)state.events[state.event_count].minutes_from_gmt;

      SrpCalendarEventManaged parsed;
      Srp_ClearCalendarEventManaged(parsed);
      int field_cursor=0;
      Srp_ExtractCalendarFieldManaged(body,open_tags[0],close_tags[0],field_cursor,parsed.title);
      Srp_ExtractCalendarFieldManaged(body,open_tags[1],close_tags[1],field_cursor,parsed.country);
      Srp_ExtractCalendarFieldManaged(body,open_tags[2],close_tags[2],field_cursor,parsed.date_text);
      Srp_ExtractCalendarFieldManaged(body,open_tags[3],close_tags[3],field_cursor,parsed.time_text);
      Srp_ExtractCalendarFieldManaged(body,open_tags[4],close_tags[4],field_cursor,parsed.impact_text);
      Srp_ExtractCalendarFieldManaged(body,open_tags[5],close_tags[5],field_cursor,parsed.forecast);
      Srp_ExtractCalendarFieldManaged(body,open_tags[6],close_tags[6],field_cursor,parsed.previous);

      if(!Srp_CalendarCountrySelectedManaged(parsed.country,report_usd,
                                               report_eur))
         continue;
      if(!Srp_CalendarImpactSelectedManaged(parsed.impact_text,
                                             high_category_mode))
         continue;
      if(!include_speaks_titles && StringFind(parsed.title,"Speaks")>=0)
         continue;
      if(!Srp_CalendarTimeSpecialAllowedManaged(parsed.time_text,
                                                 parsed.impact_text))
         continue;

      if(StringFind(parsed.title,"<![CDATA[")>=0)
         StringReplace(parsed.title,"<![CDATA[","");
      if(StringFind(parsed.title,"]]>")>=0)
         StringReplace(parsed.title,"]]>","");
      if(StringFind(parsed.title,"]]>")>=0)
         StringReplace(parsed.title,"]]>","");
      if(StringFind(parsed.forecast,"&lt;")>=0)
         StringReplace(parsed.forecast,"&lt;","");
      if(StringFind(parsed.previous,"&lt;")>=0)
         StringReplace(parsed.previous,"&lt;","");

      if(StringLen(parsed.forecast)==0)
         parsed.forecast="---";
      if(StringLen(parsed.previous)==0)
         parsed.previous="---";

      parsed.event_time=Srp_CalendarDateTimeManaged(parsed.date_text,
                                                      parsed.time_text);

      const datetime first_gmt=TimeGMT();
      const int seconds_delta=Srp_CalendarSubtractInt32Managed(
         (long)parsed.event_time,(long)first_gmt);
      parsed.minutes_from_gmt=seconds_delta/60;
      MqlDateTime event_parts;
      TimeToStruct(parsed.event_time,event_parts);
      const datetime second_gmt=TimeGMT();
      MqlDateTime now_parts;
      TimeToStruct(second_gmt,now_parts);

      parsed.impact_code=Srp_CalendarImpactCodeManaged(parsed.impact_text);
      if(parsed.impact_text=="Holiday"
         && event_parts.year==now_parts.year
         && event_parts.mon==now_parts.mon
         && event_parts.day==now_parts.day)
         parsed.minutes_from_gmt=0;

      if(!(-1 < cached_past_window_limit+parsed.minutes_from_gmt))
         continue;

      const string normalized_event_time=
         Srp_CalendarNormalizedDateTimeManaged(parsed.date_text,
                                                parsed.time_text);
      const long second_event_time=(long)StringToTime(normalized_event_time);
      parsed.event_seconds_minus_init_time_offset=
         second_event_time-(long)time_offset_seconds_9b9e4;
      state.events[state.event_count]=parsed;
      state.event_count++;
   }

   state.display_count=state.event_count;
   if(state.display_count>10)
      state.display_count=10;
   for(int i=0;i<state.display_count;i++)
      state.display_events[i]=state.events[i];

   return SRP_NEWS_CALENDAR_COMPLETED;
}

#endif

bool Srp_DeriveNewsWindowStatusManaged(
   const bool news_enabled,
   const int minutes_before,
   const int minutes_after,
   const SrpNewsCalendarStateManaged &calendar,
   bool &news_status_96240,
   int &cached_after_plus_one_9b9a0)
{

   news_status_96240=false;
   if(!news_enabled || (minutes_after|minutes_before)==0)
      return false;

   cached_after_plus_one_9b9a0=(int)((uint)minutes_after+(uint)1);

   const int maximum_samples=200;                                         
   const double no_event_sentinel=1.7976931348623157e308;           
   for(int index=0;index<maximum_samples;index++)
   {
      if(IsStopped())
         return false;

      double minutes=no_event_sentinel;
      double impact=no_event_sentinel;
      if(index<calendar.event_count)
      {
         minutes=(double)calendar.events[index].minutes_from_gmt;
         impact=calendar.events[index].impact_code;
      }

      news_status_96240=true;

      if(impact==4.0 && MathAbs(minutes)<=(double)minutes_after)
         return true;

      news_status_96240=false;
      if(minutes==no_event_sentinel || minutes>(double)minutes_before)
         return false;

      bool outside_time_window=false;
      if(!(minutes<0.0))
         outside_time_window=!((double)minutes_before>=minutes);
      else
         outside_time_window=!((double)minutes_after>=MathAbs(minutes));

      const bool outside_impact_range=
         ! (impact>=1.0) || ! (impact<=3.0);

      news_status_96240=true;
      if(!(outside_impact_range||outside_time_window))
         return true;

      news_status_96240=false;
   }

   return false;
}

#endif
#ifndef SRP_NEWS_FETCH_MQH
#define SRP_NEWS_FETCH_MQH

struct SrpNewsFetchStateManaged
{
   long last_update_9b9e8;
   bool four_hour_throttle_9b99c;
};

string Srp_ReadNewsFileManaged(const string filename,
                               const int open_mode,
                               const bool check_open)
{
   const int handle=FileOpen(filename,open_mode);
   if(check_open && handle==-1)
   {
      Print("Error in FileOpen. Error code =",_LastError);
      return NULL;
   }

   const uint size_low32=(uint)FileSize(handle);
   const int read_count=(int)size_low32;
   const string contents=FileReadString(handle,read_count);
   FileClose(handle);
   return contents;
}

void Srp_TryReadBackupManaged(string &xml,
                              const string filename="news-log_bkp.html")
{

   if(FileGetInteger(filename,1,true)==-1)
      return;

   const int handle=FileOpen(filename,0x10A5);
   if(handle==-1)
      return;

   const uint size_low32=(uint)FileSize(handle);
   xml=FileReadString(handle,(int)size_low32);
   FileClose(handle);
}

void Srp_ResetNewsUpdateAfterLimitManaged(
   SrpNewsFetchStateManaged &state)
{
   if(state.last_update_9b9e8<=0)
      return;

   long now=(long)TimeLocal();
   if(state.four_hour_throttle_9b99c)
      now-=14400;
   state.last_update_9b9e8=now+155;
}

void Srp_ReadFreshNewsCacheManaged(
   const string filename,
   SrpNewsFetchStateManaged &state,
   string &xml,
   const string backup_filename="news-log_bkp.html")
{
   const int handle=FileOpen(filename,0x10A5);
   if(handle==-1)
   {
      Print("Error in FileOpen. Error code =",_LastError);
      xml=NULL;
      return;
   }

   const uint size_low32=(uint)FileSize(handle);
   xml=FileReadString(handle,(int)size_low32);
   if(StringFind(xml,"DOCTYPE html")>=0 &&
      StringFind(xml,"exceeded the limit")>=0)
   {
      Srp_ResetNewsUpdateAfterLimitManaged(state);
      Print("Reset last update - using old file");
      FileClose(handle);
      Srp_TryReadBackupManaged(xml,backup_filename);
      return;
   }

   FileClose(handle);
}

void Srp_FetchNewsXmlManaged(const string url,
                              SrpNewsFetchStateManaged &state,
                              string &xml)
{

   xml=NULL;
   Print("news-log check for updates...");

   if(MQLInfoInteger((ENUM_MQL_INFO_INTEGER)6)!=0)
   {

      if(!FileIsExist("news-log.html",0x1000))
      {
         Print("No news-log file in tester folder");
         return;
      }
      ResetLastError();
      xml=Srp_ReadNewsFileManaged("news-log.html",0x1025,false);
      return;
   }

   ResetLastError();

   const long first_metadata=FileGetInteger("news-log.html",1,true);
   bool cache_is_fresh=false;
   long cache_modified_time=0;
   if(first_metadata!=-1)
   {
      cache_modified_time=FileGetInteger("news-log.html",3,true);
      if(cache_modified_time>0)
      {
         const long age=(long)TimeLocal()-cache_modified_time;
         cache_is_fresh=(age<310);
      }
   }

   if(cache_is_fresh)
   {

      const long displayed_age=(long)TimeLocal()-cache_modified_time;
      string freshness_message="";
      StringConcatenate(freshness_message,"News update too soon [",
                        IntegerToString(displayed_age,0,' '),
                        "seconds] - used saved file");
      Print(freshness_message);
      Srp_ReadFreshNewsCacheManaged("news-log.html",state,xml);
      return;
   }

   Print("news-log delete old file");
   FileDelete("news-log.html",0x1000);

   char request_data[];
   char response_data[];
   string response_headers;
   string headers=NULL;
   const int http_status=WebRequest("GET",url,headers,15000,
                                    request_data,response_data,
                                    response_headers);
   if(http_status==-1)
   {
      Print("WebRequest error, err.code  =",_LastError);
      return;
   }

   const int response_size=ArraySize(response_data);
   PrintFormat("File successfully downloaded, the file size in bytes  =%d.",
               response_size);

   const int write_handle=FileOpen("news-log.html",0x10A6);
   long formatter_file_modified_date=cache_modified_time;
   if(write_handle!=-1)
   {
      formatter_file_modified_date=
         FileGetInteger("news-log.html",3,true);
      FileWriteArray(write_handle,response_data,0,response_size);
      FileClose(write_handle);
   }

   if(http_status<0)
      return;

   const int read_handle=FileOpen("news-log.html",0x10A5);
   if(read_handle==-1)
   {
      Print("Error in FileOpen. Error code =",_LastError);
      return;
   }

   const uint main_size_low32=(uint)FileSize(read_handle);
   xml=FileReadString(read_handle,(int)main_size_low32);

   if(StringFind(xml,"DOCTYPE html")>=0 &&
      StringFind(xml,"exceeded the limit")>=0)
   {
      Srp_ResetNewsUpdateAfterLimitManaged(state);
      Print("Reset last update after reaching limit - using old file");
      FileClose(read_handle);
      Srp_TryReadBackupManaged(xml);
      return;
   }

   FileClose(read_handle);

   const string file_modified_text=
      (string)(datetime)formatter_file_modified_date;
   const string last_update_text=(string)(datetime)state.last_update_9b9e8;
   PrintFormat("news-log updated successfully! last modified: %s, last update: %s",
               file_modified_text,last_update_text);

   if(FileCopy("news-log.html",0x1000,"news-log_bkp.html",0x1200))
   {
      Print("Create news-file backup");
      Srp_TryReadBackupManaged(xml);
   }
}

#endif
#ifndef SRP_EXTERNAL_FILTER_REQUEST_MQH
#define SRP_EXTERNAL_FILTER_REQUEST_MQH

#ifndef SRP_EXTERNAL_FILTER_STATE_MQH
#define SRP_EXTERNAL_FILTER_STATE_MQH

#ifndef SRP_RESPONSE_FIELDS_MQH
#define SRP_RESPONSE_FIELDS_MQH

bool Srp_IsResponseWhitespace(const ushort character)
{
   return character==9 || character==10 || character==13 || character==32;
}

string Srp_ExtractResponseField(const string response,const string key)
{
   const string pattern="\""+key+"\":";
   const int found=StringFind(response,pattern,0);
   if(found<0)
      return "";

   const int size=StringLen(response);
   int start=found+StringLen(pattern);
   while(start<size && StringGetCharacter(response,start)==32)
      ++start;
   if(start>=size)
      return "";

   if(StringGetCharacter(response,start)==34)
   {
      ++start;
      int end=start;

      while(end<size && StringGetCharacter(response,end)!=34)
         ++end;
      return StringSubstr(response,start,end-start);
   }

   int end=start;
   while(end<size)
   {
      const ushort character=StringGetCharacter(response,end);
      if(character==44 || character==125)
         break;
      ++end;
   }

   string value=StringSubstr(response,start,end-start);
   StringTrimLeft(value);
   StringTrimRight(value);
   return value;
}

#endif

// Keep the external filter status between updates.
struct SrpExternalFilterState
{
   bool enabled;
   bool throttle_enabled;
   long last_attempt;
   bool trading_allowed;
   string risk_level;
   string reason;
   string event_id;
   long seconds_remaining;
};

void Srp_InitializeExternalFilterGlobalsManaged(SrpExternalFilterState &state)
{
   state.seconds_remaining=0;
   state.event_id="";
   state.reason="";
   state.risk_level="LOW";
   state.last_attempt=0;
   state.throttle_enabled=true;
   state.trading_allowed=true;
}

bool Srp_BeginExternalFilterAttempt(SrpExternalFilterState &state)
{
   if(!state.enabled)
      return false;
   const long now=(long)TimeCurrent();
   const long minimum_interval=state.throttle_enabled ? 40 : 0;
   if(now-state.last_attempt<minimum_interval)
      return false;

   state.last_attempt=(long)TimeCurrent();
   return true;
}

bool Srp_ApplyExternalFilterResponse(const int return_code,
                                   const string response,
                                   SrpExternalFilterState &state)
{
   if(return_code!=200)
      return false;
   state.trading_allowed=(Srp_ExtractResponseField(response,"trading_allowed")=="true");
   state.risk_level=Srp_ExtractResponseField(response,"risk_level");
   state.reason=Srp_ExtractResponseField(response,"reason");
   state.event_id=Srp_ExtractResponseField(response,"event_id");
   const string remaining=Srp_ExtractResponseField(response,"seconds_remaining");
   state.seconds_remaining=StringToInteger(remaining);
   return true;
}

#endif

void Srp_RunExternalFilterRequest(
   SrpExternalFilterState &state,
   const string endpoint_base,
   const string product_id,
   const string ea_version,
   const string signing_secret,
   const bool timeout_enabled)
{
   if(!Srp_BeginExternalFilterAttempt(state))
      return;

   const datetime utc=TimeGMT();

   const string signature_timestamp=(string)(long)utc;
   const string signature_source=product_id+"|"+signature_timestamp+"|"+signing_secret;

   string signature_hex="";
   {

      uchar signature_input[];
      uchar encoded_signature[];
      uchar empty_key[];
      StringToCharArray(signature_source,signature_input,0,
                        StringLen(signature_source),CP_UTF8);

      const int encoded_count=CryptEncode(CRYPT_HASH_SHA256,
                                          signature_input,
                                          empty_key,
                                          encoded_signature);
      if(encoded_count>0)
      {
         const int encoded_size=ArraySize(encoded_signature);
         for(int i=0;i<encoded_size;i++)
            signature_hex+=StringFormat("%02x",(uchar)encoded_signature[i]);
      }
   }

   string headers="X-MQL-Product-ID: "+product_id+"\r\n";
   const string timestamp=(string)(long)utc;
   headers+="X-MQL-Timestamp: "+timestamp+"\r\n";
   headers+="X-MQL-Signature: "+signature_hex+"\r\n";
   headers+="X-MQL-EA-Version: "+ea_version+"\r\n";

   const string url=endpoint_base+"/api/v1/geopolitical-filter/status";
   const int timeout_ms=timeout_enabled ? 5000 : 0;
   char post_data[];
   char response_data[];
   string response_headers;

   ResetLastError();
   const int status=WebRequest("GET",url,headers,timeout_ms,
                               post_data,response_data,response_headers);
   if(status==-1)
   {
      const int error=GetLastError();
      const string suffix=(error==0xFAE
         ? " -> add the URL to the allowed list in Options" : "");
      Print("GeoFilter: WebRequest error ",error,suffix);
      return;
   }

   const string response=CharArrayToString(response_data,0,-1,CP_UTF8);
   if(status!=200)
   {
      Print("GeoFilter: HTTP ",status," body=",response);
      return;
   }

   Srp_ApplyExternalFilterResponse(status,response,state);
}

#endif
#ifndef SRP_TIMER_DAILY_MESSAGES_MQH
#define SRP_TIMER_DAILY_MESSAGES_MQH

void Srp_PrepareDailyProfitMessageManaged(const double threshold,
                                         string &prepared_target)
{
   string amount=DoubleToString(threshold,2);
   const string currency=AccountInfoString((ENUM_ACCOUNT_INFO_STRING)36);
   StringAdd(amount,currency);
   prepared_target=amount;
}

void Srp_PrintDailyCloseManaged(const string prepared_target)
{
   string message="Daily target: ";
   StringAdd(message,prepared_target);
   StringAdd(message," reached: ");
   const string zero_amount=DoubleToString(0.0,2);
   StringAdd(message,zero_amount);
   const string currency=AccountInfoString((ENUM_ACCOUNT_INFO_STRING)36);
   StringAdd(message,currency);
   Print(message);
   Print("Block trades for the day");
}

#endif
#ifndef SRP_PANEL_UPDATE_MQH
#define SRP_PANEL_UPDATE_MQH

// Store the values displayed on the chart panel.
struct SrpPanelUpdateStateManaged
{
   uchar panel_flag_9bb80;                                                  
   bool news_enabled;                                       
   bool news_blocked;                                                     

   bool color_negative_enabled;                             
   bool color_positive_enabled;                             
   bool color_neutral_enabled;                                       

   bool ai_state_allowed;                                                               
   string ai_risk;                                                
   string ai_event;                                               
   long ai_seconds_remaining;                                
   string ai_reason;                                              
   bool ai_text_color_enabled;                                       
   bool ai_left_color_enabled;                                      

   datetime news_row_time[4];                                       
   string news_row_country[4];                                                 
   string news_row_title[4];                                                   
};

void Srp_PanelSetTextManaged(const string object_name,
                              const string value,
                              const int color_value)
{
   if(ObjectFind(0,object_name)<0)
      return;

   const string old_value=ObjectGetString(
      0,object_name,(ENUM_OBJECT_PROPERTY_STRING)6,0);
   if(old_value==value)
      return;

   ObjectSetString(0,object_name,(ENUM_OBJECT_PROPERTY_STRING)6,value);
   if(color_value!=-1)
      ObjectSetInteger(0,object_name,(ENUM_OBJECT_PROPERTY_INTEGER)0,
                       (long)color_value);
}

string Srp_PanelObjectNameManaged(const string suffix)
{
   return "SR_Panel_"+suffix;
}

string Srp_PanelSignedDoubleManaged(const double value,
                                    const int digits,
                                    const bool append_plus)
{
   string result="";

   SrpVolumeDoubleBits binary;
   binary.value=value;
   const bool unordered=((binary.bits&0x7FF0000000000000)==0x7FF0000000000000 &&
                         (binary.bits&0x000FFFFFFFFFFFFF)!=0);
   if(append_plus && (value>0.0 || unordered))
      result="+";
   StringAdd(result,DoubleToString(value,digits));
   return result;
}

string Srp_PanelSessionTextManaged(const SrpTradingScheduleSettings &schedule,
                                    const datetime current_server_time)
{
   MqlDateTime parts;
   TimeToStruct(current_server_time,parts);
   string result="";

   if(Srp_ScheduleHourWindowMatches(
      parts.hour,schedule.sydney_start_hour,schedule.sydney_end_hour))
      StringAdd(result,"Sydney ");
   if(Srp_ScheduleHourWindowMatches(
      parts.hour,schedule.tokyo_start_hour,schedule.tokyo_end_hour))
      StringAdd(result,"Tokyo ");
   if(Srp_ScheduleHourWindowMatches(
      parts.hour,schedule.london_start_hour,schedule.london_end_hour))
      StringAdd(result,"London ");
   if(Srp_ScheduleHourWindowMatches(
      parts.hour,schedule.new_york_start_hour,schedule.new_york_end_hour))
      StringAdd(result,"New_York ");

   return result;
}

int Srp_PanelPointColorManaged(const double rounded_points,
                                const SrpPanelUpdateStateManaged &state)
{

   const int point_sign=(int)rounded_points;
   if(point_sign<0)
      return state.color_negative_enabled ? (int)0x3C14DC : 0;
   if(point_sign>0)
      return state.color_positive_enabled ? (int)0x00008000 : 0;
   return state.color_neutral_enabled ? (int)0x00CDCDCD : 0;
}

void Srp_PanelUpdateReasonManaged(const SrpPanelUpdateStateManaged &state)
{
   const int ai_color=state.ai_text_color_enabled ? (int)0x00CDCDCD : 0;
   string line1=" ";
   string line2=" ";
   string main_reason=state.ai_reason;

   Srp_PanelSetTextManaged(Srp_PanelObjectNameManaged("ReasonAIF_Val1"),
                            line1,ai_color);
   Srp_PanelSetTextManaged(Srp_PanelObjectNameManaged("ReasonAIF_Val2"),
                            line2,ai_color);

   const int length=StringLen(state.ai_reason);
   if(length>=30)
   {
      const int first_break=StringFind(state.ai_reason," ",20);
      if(first_break>=0)
      {
         main_reason=StringSubstr(state.ai_reason,0,first_break);
         line1=StringSubstr(state.ai_reason,first_break);

         if(length>=50)
         {
            const int second_break=StringFind(line1," ",20);
            if(second_break>=0)
            {
               line2=StringSubstr(line1,second_break);
               line1=StringSubstr(line1,0,second_break);
            }
         }
      }
   }

   if(length>=30)
   {
      Srp_PanelSetTextManaged(
         Srp_PanelObjectNameManaged("ReasonAIF_Val1"),line1,ai_color);
      if(length>=50)
         Srp_PanelSetTextManaged(
            Srp_PanelObjectNameManaged("ReasonAIF_Val2"),line2,ai_color);
   }
   Srp_PanelSetTextManaged(Srp_PanelObjectNameManaged("ReasonAIF_Val"),
                            main_reason,ai_color);
}

void Srp_UpdatePanelManaged(
   const SrpTradeStatisticsValues &statistics,
   const SrpTradingScheduleSettings &schedule,
   const SrpPanelUpdateStateManaged &state)
{
   if(state.panel_flag_9bb80!=1)
      return;

   const long spread=SymbolInfoInteger(NULL,(ENUM_SYMBOL_INFO_INTEGER)18);
   Srp_PanelSetTextManaged(
      Srp_PanelObjectNameManaged("Spread_Val"),
      DoubleToString((double)spread,0),-1);

   const datetime session_now=TimeCurrent();
   Srp_PanelSetTextManaged(
      Srp_PanelObjectNameManaged("Session_Val"),
      Srp_PanelSessionTextManaged(schedule,session_now),-1);

   Srp_PanelSetTextManaged(
      Srp_PanelObjectNameManaged("News_Val"),
      state.news_blocked ? "Blocked" : "Allowed",-1);

   const int profit_pips_color=
      Srp_PanelPointColorManaged(statistics.rounded_point_total,state);
   string profit=Srp_PanelSignedDoubleManaged(
      statistics.closed_deal_cash_total,2,true);
   StringAdd(profit," ");
   StringAdd(profit,AccountInfoString((ENUM_ACCOUNT_INFO_STRING)36));
   Srp_PanelSetTextManaged(
      Srp_PanelObjectNameManaged("Profit_Val"),profit,profit_pips_color);

   const string pips=Srp_PanelSignedDoubleManaged(
      statistics.rounded_point_total,0,true)+" pts";
   Srp_PanelSetTextManaged(
      Srp_PanelObjectNameManaged("Pips_Val"),pips,profit_pips_color);

   Srp_PanelSetTextManaged(
      Srp_PanelObjectNameManaged("Cnt_Val"),
      IntegerToString(statistics.matching_entry_deal_count,0,0x20),-1);

   const int ai_text_color=state.ai_text_color_enabled ? (int)0x00CDCDCD : 0;
   Srp_PanelSetTextManaged(
      Srp_PanelObjectNameManaged("StateAIF_Val"),
      state.ai_state_allowed ? "TRADING ALLOWED" : "TRADING BLOCKED",
      ai_text_color);
   Srp_PanelSetTextManaged(
      Srp_PanelObjectNameManaged("RiskAIF_Val"),state.ai_risk,ai_text_color);

   const string event_value=(state.ai_event=="null" ? "-" : state.ai_event);
   Srp_PanelSetTextManaged(
      Srp_PanelObjectNameManaged("EventAIF_Val"),event_value,ai_text_color);

   string remaining="-";
   if(state.ai_seconds_remaining>0)
   {
      const long rounded_minutes=(state.ai_seconds_remaining+59)/60;

      remaining=IntegerToString(rounded_minutes,0,0x55)+" min";
   }
   const int left_color=state.ai_left_color_enabled ? (int)0x00CDCDCD : 0;
   Srp_PanelSetTextManaged(
      Srp_PanelObjectNameManaged("LeftAIF_Val"),remaining,left_color);

   Srp_PanelUpdateReasonManaged(state);

   if(state.news_enabled)
   {
      for(int index=0;index<4;index++)
      {
         string row="  ";
         if(state.news_row_time[index]!=0)
         {
            StringAdd(row,TimeToString(state.news_row_time[index],3));
            StringAdd(row," | ");
         }
         if(state.news_row_country[index]!="")
         {
            StringAdd(row,state.news_row_country[index]);
            StringAdd(row," | ");
         }
         if(state.news_row_title[index]!="")
            StringAdd(row,StringSubstr(state.news_row_title[index],0,27));

         Srp_PanelSetTextManaged(
            Srp_PanelObjectNameManaged("News_Val"+
               IntegerToString(index,0,0x20)),row,-1);
      }
   }

   TimeCurrent();
}

#endif

struct SrpTimerNewsSettings
{
   string url;
   bool report_usd;
   bool report_eur;
   bool high_category_mode;
   bool include_speaks_titles;
   int time_offset_seconds_9b9e4;
};

struct SrpTimerExternalSettings
{
   string endpoint_base;
   string product_id;
   string ea_version;
   string signing_secret;
   bool timeout_enabled;
};

void Srp_InitializeExternalPublicSettingsManaged(SrpTimerExternalSettings &settings)
{
   settings.timeout_enabled=true;
   settings.ea_version="1.00";
   settings.product_id="SCALPING_ROBOT_PRO";
   settings.endpoint_base="https://ai.mqlblue.com";
}

struct SrpTimerRuntimeState
{
   bool     news_enabled;                                      
   SrpNewsFetchStateManaged news_fetch;                                   
   string   news_xml_96248;
   bool     news_status;                                        
   int      news_condition_9c118;                                
   int      news_condition_9c110;                                
   int      cached_news_limit_9b9a0;                               
   SrpNewsCalendarStateManaged calendar;                                                                 

   bool     statistics_enabled;                                 
   double   daily_profit_threshold;                                 
   int      magic;                                                  
   bool     hidden_stop_loss;                                       
   bool     hidden_take_profit;                                     

   SrpExternalFilterState external_filter;                                       
};

void Srp_UpdateTimerPanelManaged(
   const SrpTradeStatisticsValues &statistics,
   const SrpTimerRuntimeState &state,
   const SrpTradingScheduleSettings &schedule,
   SrpPanelUpdateStateManaged &panel)
{
   if(panel.panel_flag_9bb80==1)
   {
      panel.news_enabled=state.news_enabled;
      panel.news_blocked=state.news_status;
      panel.ai_state_allowed=state.external_filter.trading_allowed;
      panel.ai_risk=state.external_filter.risk_level;
      panel.ai_event=state.external_filter.event_id;
      panel.ai_seconds_remaining=state.external_filter.seconds_remaining;
      panel.ai_reason=state.external_filter.reason;
      for(int i=0;i<4;i++)
      {
         panel.news_row_time[i]=(datetime)
            state.calendar.display_events[i].event_seconds_minus_init_time_offset;
         panel.news_row_country[i]=state.calendar.display_events[i].country;
         panel.news_row_title[i]=state.calendar.display_events[i].title;
      }
   }
   Srp_UpdatePanelManaged(statistics,schedule,panel);
}

enum SrpTimerRunResult
{
   SRP_TIMER_COMPLETED=0,
   SRP_TIMER_STATISTICS_FATAL_PATH,
   SRP_TIMER_NEWS_CALENDAR_FATAL_PATH
};

SrpTimerRunResult Srp_RunTimerNormalManaged(
   CTrade &trade,
   SrpTimerRuntimeState &state,
   SrpPanelUpdateStateManaged &panel,
   const SrpTradingScheduleSettings &schedule,
   const SrpTimerNewsSettings &news_settings,
   const SrpTimerExternalSettings &external_settings,
   const string runtime_symbol,
   long &day_scoped_storage_96168)
{

   const datetime now_local=TimeLocal();
   state.news_status=false;

   if(state.news_enabled)
   {
      const long news_interval=
         state.news_fetch.four_hour_throttle_9b99c ? 14400 : 0;
      if(state.news_fetch.last_update_9b9e8+news_interval<=(long)now_local)
      {
         state.news_fetch.last_update_9b9e8=(long)now_local;
         Srp_FetchNewsXmlManaged(news_settings.url,state.news_fetch,
                                  state.news_xml_96248);
         state.news_status=false;
      }

      if(state.news_enabled)
      {
         const SrpNewsCalendarResult calendar_result=
            Srp_ParseNewsCalendarManaged(
               state.news_xml_96248,news_settings.report_usd,
               news_settings.report_eur,news_settings.high_category_mode,
               news_settings.include_speaks_titles,
               state.cached_news_limit_9b9a0,
               news_settings.time_offset_seconds_9b9e4,state.calendar);
         if(calendar_result==SRP_NEWS_CALENDAR_CAPACITY_FATAL_PATH)
            return SRP_TIMER_NEWS_CALENDAR_FATAL_PATH;

         state.news_status=Srp_DeriveNewsWindowStatusManaged(
            state.news_enabled,state.news_condition_9c110,
            state.news_condition_9c118,state.calendar,
            state.news_status,state.cached_news_limit_9b9a0);
      }
   }

   SrpTradeStatisticsValues statistics;
   statistics.closed_deal_cash_total=0.0;
   statistics.rounded_point_total=0.0;
   statistics.matching_entry_deal_count=0;

   if(state.statistics_enabled
      || state.daily_profit_threshold!=0.0
      || !MathIsValidNumber(state.daily_profit_threshold))
   {
      const SrpTradeStatisticsResult result=
         Srp_ComputeTradeStatisticsManaged(state.magic,statistics);
      if(result==SRP_TRADE_STATISTICS_DIVISION_FATAL_PATH)
         return SRP_TIMER_STATISTICS_FATAL_PATH;
   }

   string prepared_daily_target="";
   if(state.daily_profit_threshold!=0.0
      || !MathIsValidNumber(state.daily_profit_threshold))
      Srp_PrepareDailyProfitMessageManaged(state.daily_profit_threshold,
                                            prepared_daily_target);

   if(state.daily_profit_threshold!=0.0
      && state.daily_profit_threshold<=0.0
      && ((ulong)day_scoped_storage_96168&(ulong)255)==0)
   {
      const uint closed_count=Srp_CloseMatchingPositionsNormalManaged(
         trade,runtime_symbol,runtime_symbol,state.magic,
         state.hidden_stop_loss,state.hidden_take_profit);
      if((int)closed_count>0)
      {
         Srp_PrintDailyCloseManaged(prepared_daily_target);
         day_scoped_storage_96168=(long)(
            ((ulong)day_scoped_storage_96168&~(ulong)255)|(ulong)1);
      }
   }

   Srp_RunExternalFilterRequest(
      state.external_filter,external_settings.endpoint_base,
      external_settings.product_id,external_settings.ea_version,
      external_settings.signing_secret,external_settings.timeout_enabled);

   Srp_UpdateTimerPanelManaged(statistics,state,schedule,panel);
   return SRP_TIMER_COMPLETED;
}

#endif

enum SrpTickPrefixStatus
{
   SRP_TICK_PREFIX_QUOTE_READY=0,
   SRP_TICK_PREFIX_ACCOUNT_EXIT,
   SRP_TICK_PREFIX_TIMER_FATAL_PATH,
   SRP_TICK_PREFIX_QUOTE_FAILED
};

struct SrpTickPrefixResult
{
   SrpTickPrefixStatus status;
   SrpAccountGuardResult account_result;
   SrpTimerRunResult timer_result;
   bool schedule_allows_entries;
   MqlTick tick;
};

SrpTickPrefixStatus Srp_RunOnTickPrefixManaged(
   CTrade &trade,
   const string runtime_symbol,
   const int magic,
   const bool hidden_stop_loss,
   const bool hidden_take_profit,
   const bool trade_suppressed,
   const int minimum_distance_points,
   const bool timer_registered_9b9f0,
   bool &stopout_latch_9bb54,
   long &day_scoped_storage_96168,
   SrpPendingOrderCleanupScratch &pending_scratch,
   SrpTimerRuntimeState &timer_state,
   SrpPanelUpdateStateManaged &panel_state,
   const SrpTimerNewsSettings &news_settings,
   const SrpTimerExternalSettings &external_settings,
   const SrpTradingScheduleSettings &schedule_settings,
   SrpTradingScheduleState &schedule_state,
   SrpTickPrefixResult &out)
{
   out.status=SRP_TICK_PREFIX_ACCOUNT_EXIT;
   out.schedule_allows_entries=false;
   out.account_result=Srp_ProcessAccountGuardManaged(
      trade,runtime_symbol,magic,hidden_stop_loss,hidden_take_profit,
      trade_suppressed,minimum_distance_points,pending_scratch,
      stopout_latch_9bb54);
   if(out.account_result!=SRP_ACCOUNT_GUARD_CONTINUE)
      return out.status;

   out.timer_result=SRP_TIMER_COMPLETED;
   if(!timer_registered_9b9f0)
   {
      out.timer_result=Srp_RunTimerNormalManaged(
         trade,timer_state,panel_state,schedule_settings,news_settings,external_settings,
         runtime_symbol,
         day_scoped_storage_96168);
      if(out.timer_result!=SRP_TIMER_COMPLETED)
      {
         out.status=SRP_TICK_PREFIX_TIMER_FATAL_PATH;
         return out.status;
      }
   }

   out.schedule_allows_entries=Srp_TradingScheduleAllows(
      schedule_settings,schedule_state,day_scoped_storage_96168);

   if(!SymbolInfoTick(NULL,out.tick))
   {
      const int error=GetLastError();
      Print("Getting last tick information failed: ",error);
      out.status=SRP_TICK_PREFIX_QUOTE_FAILED;
      return out.status;
   }
   out.status=SRP_TICK_PREFIX_QUOTE_READY;
   return out.status;
}

int Srp_ApplyPositionEntryContextToOrderInputsManaged(
   const SrpPositionEntryCollector &collector,
   SrpEntryOrderInputs &entry_inputs)
{
   const int branch_index=Srp_PositionEntryBranchIndexManaged(collector);
   entry_inputs.branch_index=branch_index;
   entry_inputs.supplied_runtime=Srp_EntryRuntimeFromLargestVolumeManaged(collector);
   entry_inputs.extra_free_margin=collector.extra_margin;
   return branch_index;
}

SrpVolatilityConfirmationResult Srp_ProcessPendingVolatilityFromContextManaged(
   const bool enabled,
   const int wait_seconds,
   const int max_deviation_points,
   SrpEntryOrderInputs &entry_inputs,
   const SrpPositionEntryCollector &collector,
   SrpVolatilityConfirmationState &state,
   int &last_processed_state)
{
   const int branch_index=
      Srp_ApplyPositionEntryContextToOrderInputsManaged(collector,entry_inputs);
   return Srp_HandleVolatilityConfirmationManaged(
      enabled,branch_index,wait_seconds,max_deviation_points,entry_inputs,
      state,last_processed_state);
}

#endif

#endif // SRP_CLEAN_ONTICK_ENTRY_TIMER_MQH
