//+------------------------------------------------------------------+
//| EntryOrderPaths.mqh                                              |
//| 模块：手数计算与入场下单路径                                                 |
//+------------------------------------------------------------------+
/// @file EntryOrderPaths.mqh
/// @brief 负责基础手数计算、历史恢复手数、挂单剩余容量限制、保证金防护及入场下单请求。
/// @note 内部保留原始 SRP_ENTRY_ORDER_PATHS_MQH 逻辑。
#ifndef SRP_CLEAN_ENTRY_ORDER_PATHS_MQH
#define SRP_CLEAN_ENTRY_ORDER_PATHS_MQH

#ifndef SRP_ENTRY_ORDER_PATHS_MQH
#define SRP_ENTRY_ORDER_PATHS_MQH

#ifndef SRP_BASE_VOLUME_MQH
#define SRP_BASE_VOLUME_MQH

#define SRP_BASE_VOLUME_RISK_DIVISOR 1000.0
#define SRP_BASE_VOLUME_ROUND_BIAS  0.5000001
#define SRP_BASE_VOLUME_NEG_LN10   -2.3025850929940455

double Srp_BaseVolumeRoundManaged(const double value,const double scale)
{
   const long whole=Srp_TruncateVolumeUnits64(value);
   if(whole==(long)0x8000000000000000)
      return value;
   const double whole_as_double=(double)whole;
   const double fraction=value-whole_as_double;
   const double bias=(value>0.0)
                     ? SRP_BASE_VOLUME_ROUND_BIAS
                     : -SRP_BASE_VOLUME_ROUND_BIAS;
   const long rounded_fraction=Srp_TruncateVolumeUnits64(fraction*scale+bias);
   return whole_as_double+(double)rounded_fraction/scale;
}

int Srp_BaseVolumeScaleIndex(const double log_step)
{
   const double quotient=log_step/SRP_BASE_VOLUME_NEG_LN10;
   const int signed_index=Srp_TruncateVolumeUnits32Managed(quotient);
   const uint unsigned_index=(uint)signed_index;
   int index=11;
   if(unsigned_index<11)
      index=(int)unsigned_index;
   return index;
}

double Srp_CalculateBaseVolume(const int lot_mode,
                               const double lots,
                               const double risk,
                               const string symbol)
{
   if(lot_mode==0)
      return lots;

   const double volume_step=SymbolInfoDouble(symbol,SYMBOL_VOLUME_STEP);
   const double ask=SymbolInfoDouble(symbol,SYMBOL_ASK);

   double margin=0.0;

   const bool ignored_margin_result=OrderCalcMargin(ORDER_TYPE_BUY,symbol,volume_step,ask,margin);

   const double log_step=MathLog(volume_step);

   const double volume_max=Srp_BaseVolumeRoundManaged(
                              SymbolInfoDouble(symbol,SYMBOL_VOLUME_MAX),
                              100.0);
   const double volume_min=Srp_BaseVolumeRoundManaged(
                              SymbolInfoDouble(symbol,SYMBOL_VOLUME_MIN),
                              100.0);
   const double lower_limit=MathMax(volume_min,volume_step);

   if(!(margin>0.0))
      return lower_limit;

   const double balance=AccountInfoDouble(ACCOUNT_BALANCE);
   const double raw_volume=volume_step*((risk/SRP_BASE_VOLUME_RISK_DIVISOR)
                                        *balance)/margin;

   static const double scale_table[12]={
      1.0,
      10.0,
      100.0,
      1000.0,
      10000.0,
      100000.0,
      1000000.0,
      10000000.0,
      100000000.0,
      1000000000.0,
      10000000000.0,
      100000000000.0
   };

   double rounded_volume=raw_volume;
   const long whole=Srp_TruncateVolumeUnits64(raw_volume);

   if(whole!=(long)0x8000000000000000)
   {
      const double whole_as_double=(double)whole;
      const double fraction=raw_volume-whole_as_double;
      const int scale_index=Srp_BaseVolumeScaleIndex(log_step);
      const double scale=scale_table[scale_index];
      const double bias=(raw_volume>0.0)
                        ? SRP_BASE_VOLUME_ROUND_BIAS
                        : -SRP_BASE_VOLUME_ROUND_BIAS;
      const long rounded_fraction=Srp_TruncateVolumeUnits64(fraction*scale+bias);
      rounded_volume=whole_as_double+(double)rounded_fraction/scale;
   }

   return MathMax(MathMin(rounded_volume,volume_max),lower_limit);
}

#endif
#ifndef SRP_VOLUME_SELECTION_MQH
#define SRP_VOLUME_SELECTION_MQH

#ifndef SRP_HISTORY_RECOVERY_MQH
#define SRP_HISTORY_RECOVERY_MQH

double Srp_HistoryRecoveryVolume(const double base_volume,
                                const string symbol,
                                const int magic,
                                const double recovery_multiplier)
{
   const datetime now=TimeCurrent();
   HistorySelect(0,now);                                               
   const int total=HistoryDealsTotal();
   long accepted_time=0;
   double selected_net=0.0;
   double selected_volume=0.0;

   for(int index=total-1;index>=0;--index)
   {
      const ulong ticket=HistoryDealGetTicket(index);
      if(HistoryDealGetString(ticket,DEAL_SYMBOL)!=symbol)
         continue;
      if(HistoryDealGetInteger(ticket,DEAL_MAGIC)!=(long)magic)
         continue;
      if(HistoryDealGetInteger(ticket,DEAL_ENTRY)!=DEAL_ENTRY_IN)
         continue;
      if(HistoryDealGetInteger(ticket,DEAL_TIME)<accepted_time)
         continue;

      accepted_time=HistoryDealGetInteger(ticket,DEAL_TIME);
      selected_net=HistoryDealGetDouble(ticket,DEAL_PROFIT);
      selected_net+=HistoryDealGetDouble(ticket,DEAL_SWAP);
      selected_net+=HistoryDealGetDouble(ticket,DEAL_COMMISSION);
      selected_volume=HistoryDealGetDouble(ticket,DEAL_VOLUME);
   }

   if(selected_net<0.0 && selected_volume!=0.0)
      return selected_volume*recovery_multiplier;
   return base_volume;
}

#endif

struct SrpVolumeSelectionSettings
{
   bool recovery_enabled;
   double recovery_multiplier;
   bool aggressive_enabled;
   double aggressive_multiplier;
   bool dynamic_increase_enabled;
   double lot_increase;
   int increase_from_index;
};

double Srp_SelectUnquantizedEntryVolume(const double base_volume,
                                       const int branch_index,
                                       const double supplied_runtime,
                                       const string symbol,
                                       const int magic,
                                       const SrpVolumeSelectionSettings &settings)
{
   if(branch_index==0)
   {
      if(settings.recovery_enabled)
         return Srp_HistoryRecoveryVolume(base_volume,symbol,magic,
                                          settings.recovery_multiplier);
      return base_volume;
   }

   if(settings.aggressive_enabled && supplied_runtime>0.0)
      return supplied_runtime*settings.aggressive_multiplier;

   if(settings.dynamic_increase_enabled && supplied_runtime>0.0
      && settings.increase_from_index<=branch_index)
      return supplied_runtime+settings.lot_increase;

   return base_volume;
}

#endif
#ifndef SRP_PENDING_VOLUME_LIMIT_MQH
#define SRP_PENDING_VOLUME_LIMIT_MQH

double Srp_RemainingVolumeManaged(const double maximum,
                                  const double symbol_limit,
                                  const double selected_position_volume,
                                  const double sum_initial_pending_volume)
{
   double remaining=(symbol_limit==0.0 ? maximum : symbol_limit);
   if(selected_position_volume>=0.0)
   {
      remaining=remaining-selected_position_volume;
      if(0.0>=remaining)
         return 0.0;
   }
   remaining=remaining-sum_initial_pending_volume;

   if(remaining>maximum)
      return maximum;
   return remaining;
}

double Srp_CollectRemainingVolumeManaged(const string requested_symbol)
{

   const double maximum=SymbolInfoDouble(NULL,SYMBOL_VOLUME_MAX);
   const double symbol_limit=SymbolInfoDouble(NULL,SYMBOL_VOLUME_LIMIT);
   double selected_position_volume=-1.0;
   if(PositionSelect(requested_symbol))
      selected_position_volume=PositionGetDouble(POSITION_VOLUME);

   const int total=OrdersTotal();
   double sum_initial_pending_volume=0.0;
   for(int index=0;index<total;++index)
   {
      if(OrderGetTicket(index)==0)
         continue;
      const string order_symbol=OrderGetString(ORDER_SYMBOL);
      if(order_symbol==requested_symbol)
         sum_initial_pending_volume=
            sum_initial_pending_volume+OrderGetDouble(ORDER_VOLUME_INITIAL);
   }
   return Srp_RemainingVolumeManaged(maximum,symbol_limit,
                                     selected_position_volume,
                                     sum_initial_pending_volume);
}

#endif
#ifndef SRP_MARGIN_GUARD_MQH
#define SRP_MARGIN_GUARD_MQH

bool Srp_MarginGuardManaged(const string symbol,
                             const double volume,
                             const int order_type_code,
                             const double requested_price,
                             const double extra_free_margin)
{

   ResetLastError();

   MqlTick tick;

   const bool ignored_tick_result=SymbolInfoTick(symbol,tick);

   double price=requested_price;
   if(price==0.0)
   {
      if(order_type_code==5)
         price=tick.bid;
      else
         price=tick.ask;
   }

   const double free_margin=AccountInfoDouble(ACCOUNT_MARGIN_FREE);
   const int margin_side=(int)MathMod((double)order_type_code,2.0);
   double calculated_margin=0.0;
   if(!OrderCalcMargin((ENUM_ORDER_TYPE)margin_side,
                       symbol,
                       volume,
                       price,
                       calculated_margin))
   {

      const int error_code=GetLastError();
      Print("Error in ","CheckMoneyForTradeAll"," code=",error_code);
      return false;
   }

   const double available_margin=free_margin-extra_free_margin;

   if(!(calculated_margin>available_margin))
      return true;

   const int error_code=GetLastError();
   const string order_type_name=EnumToString((ENUM_ORDER_TYPE)order_type_code);
   Print("Not enough money for ",
         order_type_name,
         " ",
         volume,
         " ",
         symbol,
         " Error code=",
         error_code);
   return false;
}

#endif
#ifndef SRP_PENDING_ORDER_REQUEST_MQH
#define SRP_PENDING_ORDER_REQUEST_MQH

void Srp_SendPendingOrderManaged(const string symbol,
                                  const int order_type_code,
                                  const double volume,
                                  const double price,
                                  const int max_slippage,
                                  const string comment,
                                  const int magic)
{

   MqlTradeRequest request={};
   MqlTradeResult result={};

   request.action=TRADE_ACTION_PENDING;
   request.magic=(ulong)(long)magic;
   request.order=0;
   request.symbol=symbol;
   request.volume=volume;
   request.price=price;
   request.stoplimit=0.0;
   request.sl=0.0;
   request.tp=0.0;
   request.deviation=(ulong)(long)max_slippage;
   request.type=(ENUM_ORDER_TYPE)order_type_code;
   request.comment=comment;

   const uint execution_mode=(uint)SymbolInfoInteger(symbol,
                                                      SYMBOL_TRADE_EXEMODE);
   const uint filling_flags=(uint)SymbolInfoInteger(symbol,
                                                     SYMBOL_FILLING_MODE);

   uint filling_code=(uint)ORDER_FILLING_FOK;
   if(filling_flags!=0 && (filling_flags & 1)!=0)
   {
      filling_code=(uint)ORDER_FILLING_FOK;
   }
   else if((execution_mode & 0xFFFFFFFD)==1)
   {
      filling_code=(uint)ORDER_FILLING_RETURN;
   }
   else if(filling_flags==2)
   {
      filling_code=(uint)ORDER_FILLING_IOC;
   }

   request.type_filling=(ENUM_ORDER_TYPE_FILLING)filling_code;
   request.type_time=(ENUM_ORDER_TYPE_TIME)0;
   request.expiration=0;
   request.position=0;
   request.position_by=0;

   const bool ignored_send_result=OrderSend(request,result);
}

bool Srp_HasAccountOrderCapacityManaged()
{
   const int limit=(int)AccountInfoInteger(ACCOUNT_LIMIT_ORDERS);
   if(limit==0)
      return true;
   return OrdersTotal()<limit;
}

#endif

enum SrpEntryOrderPathResult
{
   SRP_ENTRY_ORDER_SENT_TO_ORDERSEND=0,
   SRP_ENTRY_ORDER_DISTANCE_REJECTED,
   SRP_ENTRY_ORDER_VOLUME_LIMIT_REJECTED,
   SRP_ENTRY_ORDER_MARGIN_REJECTED,
   SRP_ENTRY_ORDER_ACCOUNT_LIMIT_REJECTED
};

struct SrpEntryOrderInputs
{
   int branch_index;                                          
   double supplied_runtime;                                               
   int state_value;                                 
   double extra_free_margin;                                                        
   MqlTick quote;                                                                   

   string symbol;
   int magic;
   string comment;
   int max_slippage;

   int lot_mode;
   double lots;
   double risk;
   double recovery_multiplier;
   bool recovery_enabled;
   bool aggressive_enabled;
   double aggressive_multiplier;
   bool dynamic_increase_enabled;
   double lot_increase;
   int increase_from_index;

   int entry_distance_points;
   double point;                                                                
   int broker_minimum_distance_points;                                                                           
};

double Srp_NormalizeEntryPriceManaged(const double value)
{
   const double quantum=SymbolInfoDouble(_Symbol,SYMBOL_TRADE_TICK_SIZE);
   if(quantum!=0.0)
   {
      const double units=Srp_RoundVolumeUnitsManaged(value/quantum);
      return units*quantum;
   }
   return Srp_NormalizeFilterValue(value,_Symbol);
}

SrpEntryOrderPathResult Srp_RunEntryOrderPathManaged(
   const bool buy_stop,
   const SrpEntryOrderInputs &settings,
   int &persistent_state)
{
   SrpVolumeSelectionSettings selection;
   selection.recovery_enabled=settings.recovery_enabled;
   selection.recovery_multiplier=settings.recovery_multiplier;
   selection.aggressive_enabled=settings.aggressive_enabled;
   selection.aggressive_multiplier=settings.aggressive_multiplier;
   selection.dynamic_increase_enabled=settings.dynamic_increase_enabled;
   selection.lot_increase=settings.lot_increase;
   selection.increase_from_index=settings.increase_from_index;

   const double base_volume=Srp_CalculateBaseVolume(settings.lot_mode,
                                                      settings.lots,
                                                      settings.risk,
                                                      settings.symbol);
   const double selected_volume=Srp_SelectUnquantizedEntryVolume(
      base_volume,settings.branch_index,settings.supplied_runtime,
      settings.symbol,settings.magic,selection);
   const double volume=Srp_QuantizeEntryVolume(selected_volume,settings.symbol);

   double requested_price;
   double base_quote;
   if(buy_stop)
   {
      base_quote=settings.quote.ask;                           
      requested_price=Srp_NormalizeEntryPriceManaged(
         (double)settings.entry_distance_points*settings.point+base_quote);
   }
   else
   {
      base_quote=settings.quote.bid;                           
      requested_price=Srp_NormalizeEntryPriceManaged(
         base_quote-(double)settings.entry_distance_points*settings.point);
   }

   const double minimum_gap=(double)settings.broker_minimum_distance_points*
                            settings.point;
   if(buy_stop)
   {
      if(requested_price-base_quote<=minimum_gap)
      {
         Print(" Buystop price is too close - block new trades");
         persistent_state=settings.state_value;
         return SRP_ENTRY_ORDER_DISTANCE_REJECTED;
      }
   }
   else if(base_quote-requested_price<=minimum_gap)
   {
      Print(" Sellstop price is too close - block new trades");
      persistent_state=settings.state_value;
      return SRP_ENTRY_ORDER_DISTANCE_REJECTED;
   }

   const double remaining=Srp_CollectRemainingVolumeManaged(settings.symbol);

   if(volume>remaining)
   {
      persistent_state=settings.state_value;
      return SRP_ENTRY_ORDER_VOLUME_LIMIT_REJECTED;
   }

   const int order_type=buy_stop ? 4 : 5;
   if(!Srp_MarginGuardManaged(settings.symbol,volume,order_type,requested_price,
                               settings.extra_free_margin))
   {
      persistent_state=settings.state_value;
      return SRP_ENTRY_ORDER_MARGIN_REJECTED;
   }

   if(!Srp_HasAccountOrderCapacityManaged())
   {
      persistent_state=settings.state_value;
      return SRP_ENTRY_ORDER_ACCOUNT_LIMIT_REJECTED;
   }

   Srp_SendPendingOrderManaged(settings.symbol,order_type,volume,requested_price,
                                settings.max_slippage,settings.comment,
                                settings.magic);

   return SRP_ENTRY_ORDER_SENT_TO_ORDERSEND;
}

#endif

#endif // SRP_CLEAN_ENTRY_ORDER_PATHS_MQH
