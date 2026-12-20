//+------------------------------------------------------------------+
//| OnTickMarketPrelude.mqh                                          |
//| 模块：Tick 尖峰状态与数组容器                                              |
//+------------------------------------------------------------------+
/// @file OnTickMarketPrelude.mqh
/// @brief 包含 Tick 尖峰检测数据结构与托管动态数组容器。
/// @note 无损提取自 SRP_ONTICK_PRE_POSITION_PRELUDE_MQH。
#ifndef SRP_CLEAN_ONTICK_PRELUDE_MQH
#define SRP_CLEAN_ONTICK_PRELUDE_MQH

#ifndef SRP_ONTICK_PRE_POSITION_PRELUDE_MQH
#define SRP_ONTICK_PRE_POSITION_PRELUDE_MQH

#ifndef SRP_TICK_SPIKE_STATE_MQH
#define SRP_TICK_SPIKE_STATE_MQH

#ifndef SRP_MANAGED_ARRAY_CONTAINERS_MQH
#define SRP_MANAGED_ARRAY_CONTAINERS_MQH

#include <Arrays\ArrayInt.mqh>
#include <Arrays\ArrayDouble.mqh>

int Srp_ManagedArrayWrapAdd32(const int left,const int right)
{
   return (int)((uint)left+(uint)right);
}

int Srp_ManagedArrayWrapSub32(const int left,const int right)
{
   return (int)((uint)left-(uint)right);
}

int Srp_ManagedArrayWrapMul32(const int left,const int right)
{
   return (int)((uint)left*(uint)right);
}

class SrpManagedArrayInt : public CArrayInt
{
public:

   void ResetLogicalCountManaged()
   {
      m_data_total=0;
   }

   bool AddRaw(const int element,bool &runtime_error)
   {
      runtime_error=false;
      int available=Srp_ManagedArrayWrapSub32(m_data_max,m_data_total);
      if(available<=0)
      {
         const int step=m_step_resize;
         if(step==0)
         {
            runtime_error=true;
            return false;
         }

         const int numerator=Srp_ManagedArrayWrapSub32(1,available);
         if(numerator==(-2147483647-1) && step==-1)
         {
            runtime_error=true;
            return false;
         }
         const int quotient=numerator/step;
         const int rounded_steps=Srp_ManagedArrayWrapAdd32(quotient,1);
         const int growth=Srp_ManagedArrayWrapMul32(rounded_steps,step);
         const int new_capacity=Srp_ManagedArrayWrapAdd32(m_data_max,growth);
         if(new_capacity<0)
            return false;

         const int resized=ArrayResize(m_data,new_capacity,0);
         m_data_max=resized;
         if(resized==-1)
            m_data_max=ArraySize(m_data);

         available=Srp_ManagedArrayWrapSub32(m_data_max,m_data_total);
      }
      if(available<=0)
         return false;

      const int index=m_data_total;
      m_data_total=Srp_ManagedArrayWrapAdd32(m_data_total,1);

      m_data[index]=element;
      m_sort_mode=-1;
      return true;
   }

   int AtRaw(const int index,bool &runtime_error) const
   {
      runtime_error=false;
      if(m_data_total<=index)
         return 2147483647;

      return m_data[index];
   }

   bool DeleteRaw(const int index,bool &runtime_error)
   {
      runtime_error=false;
      const int count=m_data_total;
      if(count<=index)
         return false;

      int last=Srp_ManagedArrayWrapSub32(count,1);
      if(last<=index)
      {
         m_data_total=last;
         return true;
      }
      if(index<-1)
         return false;

      const int move_count=Srp_ManagedArrayWrapSub32(
         Srp_ManagedArrayWrapSub32(count,index),1);
      if(move_count<0)
         return false;
      if(move_count==0)
      {
         if(index<0)
            return false;
         m_data_total=last;
         return true;
      }

      int destination=index;
      int source=Srp_ManagedArrayWrapAdd32(index,1);
      for(int moved=0;moved<move_count;moved++)
      {
         const int moved_value=m_data[source];
         m_data[destination]=moved_value;
         destination=source;
         source=Srp_ManagedArrayWrapAdd32(source,1);
      }

      m_data_total=last;
      return true;
   }
};

class SrpManagedArrayDouble : public CArrayDouble
{
public:
   void ResetLogicalCountManaged()
   {
      m_data_total=0;
   }

   bool AddRaw(const double element,bool &runtime_error)
   {
      runtime_error=false;
      int available=Srp_ManagedArrayWrapSub32(m_data_max,m_data_total);
      if(available<=0)
      {
         const int step=m_step_resize;
         if(step==0)
         {
            runtime_error=true;
            return false;
         }

         const int numerator=Srp_ManagedArrayWrapSub32(1,available);
         if(numerator==(-2147483647-1) && step==-1)
         {
            runtime_error=true;
            return false;
         }
         const int quotient=numerator/step;
         const int rounded_steps=Srp_ManagedArrayWrapAdd32(quotient,1);
         const int growth=Srp_ManagedArrayWrapMul32(rounded_steps,step);
         const int new_capacity=Srp_ManagedArrayWrapAdd32(m_data_max,growth);
         if(new_capacity<0)
            return false;

         const int resized=ArrayResize(m_data,new_capacity,0);
         m_data_max=resized;
         if(resized==-1)
            m_data_max=ArraySize(m_data);
         available=Srp_ManagedArrayWrapSub32(m_data_max,m_data_total);
      }
      if(available<=0)
         return false;

      const int index=m_data_total;
      m_data_total=Srp_ManagedArrayWrapAdd32(m_data_total,1);

      m_data[index]=element;
      m_sort_mode=-1;
      return true;
   }

   double AtRaw(const int index,bool &runtime_error) const
   {
      runtime_error=false;
      if(m_data_total<=index)
         return DBL_MAX;

      return m_data[index];
   }

   bool DeleteRaw(const int index,bool &runtime_error)
   {
      runtime_error=false;
      const int count=m_data_total;
      if(count<=index)
         return false;

      const int last=Srp_ManagedArrayWrapSub32(count,1);
      if(last<=index)
      {
         m_data_total=last;
         return true;
      }
      if(index<-1)
         return false;

      const int move_count=Srp_ManagedArrayWrapSub32(
         Srp_ManagedArrayWrapSub32(count,index),1);
      if(move_count<0)
         return false;
      if(move_count==0)
      {
         if(index<0)
            return false;
         m_data_total=last;
         return true;
      }

      int destination=index;
      int source=Srp_ManagedArrayWrapAdd32(index,1);
      for(int moved=0;moved<move_count;moved++)
      {
         const double moved_value=m_data[source];
         m_data[destination]=moved_value;
         destination=source;
         source=Srp_ManagedArrayWrapAdd32(source,1);
      }

      m_data_total=last;
      return true;
   }
};

#endif

int Srp_TickSpikeWrapMul32(const int value,const int multiplier)
{
   return (int)((uint)value*(uint)multiplier);
}

int Srp_TickSpikeWrapSub32(const int left,const int right)
{
   return (int)((uint)left-(uint)right);
}

int Srp_TickSpikeMillisecondsFromSeconds32(const long seconds)
{
   return (int)((uint)seconds*(uint)1000);
}

union SrpTickSpikeDoubleBits
{
   double value;
   ulong bits;
};

double Srp_TickSpikeAbsoluteDifference(const double current,const double sample)
{
   SrpTickSpikeDoubleBits value;
   value.value=current-sample;
   value.bits=value.bits&0x7fffffffffffffff;
   return value.value;
}

void Srp_TickSpikeAppendInt(SrpManagedArrayInt &values,const int value,
                            bool &runtime_error)
{
   values.AddRaw(value,runtime_error);
}

void Srp_TickSpikeAppendDouble(SrpManagedArrayDouble &values,
                               const double value,bool &runtime_error)
{
   values.AddRaw(value,runtime_error);
}

void Srp_TickSpikeRemoveIntAt(SrpManagedArrayInt &values,const int index,
                              bool &runtime_error)
{
   values.DeleteRaw(index,runtime_error);
}

void Srp_TickSpikeRemoveDoubleAt(SrpManagedArrayDouble &values,
                                 const int index,bool &runtime_error)
{
   values.DeleteRaw(index,runtime_error);
}

bool Srp_ProcessTickSpikeState(
   const bool is_tester,
   const bool activity_enabled,
   const int activity_period_seconds,
   SrpManagedArrayInt &activity_ms,
   const bool detector_enabled,
   const int window1_seconds,
   const int threshold1_points,
   const int window2_seconds,
   const int threshold2_points,
   const int window3_seconds,
   const int threshold3_points,
   const int cooldown_minutes,
   const string symbol,
   const double point,
   SrpManagedArrayInt &sample_ms,
   SrpManagedArrayDouble &sample_bid,
   long &cooldown_time_seconds,
   bool &spike_detected,
   bool &raw_array_runtime_error)
{
   spike_detected=false;
   raw_array_runtime_error=false;

   if(activity_enabled)
   {
      int activity_now_ms=0;
      if(is_tester)
         activity_now_ms=Srp_TickSpikeMillisecondsFromSeconds32((long)TimeCurrent());
      else
         activity_now_ms=(int)GetTickCount();

      Srp_TickSpikeAppendInt(activity_ms,activity_now_ms,
                             raw_array_runtime_error);
      if(raw_array_runtime_error)
         return false;

      const int activity_cutoff=Srp_TickSpikeWrapSub32(
         activity_now_ms,Srp_TickSpikeWrapMul32(activity_period_seconds,1000));
      for(int i=activity_ms.Total()-1;i>=0;i--)
      {
         bool access_error=false;
         const int sample_ms_at_i=activity_ms.AtRaw(i,access_error);
         if(access_error)
         {
            raw_array_runtime_error=true;
            return false;
         }
         if((uint)sample_ms_at_i<(uint)activity_cutoff)
         {
            bool delete_error=false;
            Srp_TickSpikeRemoveIntAt(activity_ms,i,delete_error);
            if(delete_error)
            {
               raw_array_runtime_error=true;
               return false;
            }
         }
      }
   }

   if(!detector_enabled)
      return true;

   const long now_seconds=(long)TimeCurrent();
   if(cooldown_time_seconds!=0)
   {
      const int cooldown_seconds32=Srp_TickSpikeWrapMul32(cooldown_minutes,60);
      if(now_seconds-cooldown_time_seconds>=(long)cooldown_seconds32)
         cooldown_time_seconds=0;
   }

   int current_ms=0;
   if(is_tester)
      current_ms=Srp_TickSpikeMillisecondsFromSeconds32(now_seconds);
   else
      current_ms=(int)GetTickCount();

   const double current_bid=SymbolInfoDouble(symbol,SYMBOL_BID);
   Srp_TickSpikeAppendInt(sample_ms,current_ms,raw_array_runtime_error);
   if(raw_array_runtime_error)
      return false;
   Srp_TickSpikeAppendDouble(sample_bid,current_bid,raw_array_runtime_error);
   if(raw_array_runtime_error)
      return false;

   int max_window_seconds=window1_seconds;
   if(window2_seconds>max_window_seconds)
      max_window_seconds=window2_seconds;
   if(window3_seconds>max_window_seconds)
      max_window_seconds=window3_seconds;

   const int window1_ms=Srp_TickSpikeWrapMul32(window1_seconds,1000);
   const int window2_ms=Srp_TickSpikeWrapMul32(window2_seconds,1000);
   const int window3_ms=Srp_TickSpikeWrapMul32(window3_seconds,1000);
   const int prune_cutoff=Srp_TickSpikeWrapSub32(
      Srp_TickSpikeWrapSub32(current_ms,
         Srp_TickSpikeWrapMul32(max_window_seconds,1000)),1000);

   bool found1=false;
   bool found2=false;
   bool found3=false;

   for(int i=sample_ms.Total()-1;i>=0;i--)
   {
      bool time_access_error=false;
      const int sample_time=Srp_TickSpikeWrapSub32(
         current_ms,sample_ms.AtRaw(i,time_access_error));
      if(time_access_error)
      {
         raw_array_runtime_error=true;
         return false;
      }
      const int age_ms=sample_time;

      if(!found1 && age_ms>=window1_ms)
      {
         found1=true;
         bool price_access_error=false;
         const double sample_price=sample_bid.AtRaw(i,price_access_error);
         if(price_access_error)
         {
            raw_array_runtime_error=true;
            return false;
         }
         if(Srp_TickSpikeAbsoluteDifference(current_bid,sample_price)>
            (double)threshold1_points*point)
         {
            cooldown_time_seconds=now_seconds;
            spike_detected=true;
         }
      }
      if(!found2 && age_ms>=window2_ms)
      {
         found2=true;
         bool price_access_error=false;
         const double sample_price=sample_bid.AtRaw(i,price_access_error);
         if(price_access_error)
         {
            raw_array_runtime_error=true;
            return false;
         }
         if(Srp_TickSpikeAbsoluteDifference(current_bid,sample_price)>
            (double)threshold2_points*point)
         {
            cooldown_time_seconds=now_seconds;
            spike_detected=true;
         }
      }
      if(!found3 && age_ms>=window3_ms)
      {
         found3=true;
         bool price_access_error=false;
         const double sample_price=sample_bid.AtRaw(i,price_access_error);
         if(price_access_error)
         {
            raw_array_runtime_error=true;
            return false;
         }
         if(Srp_TickSpikeAbsoluteDifference(current_bid,sample_price)>
            (double)threshold3_points*point)
         {
            cooldown_time_seconds=now_seconds;
            spike_detected=true;
         }
      }

      bool prune_access_error=false;
      const int prune_timestamp=sample_ms.AtRaw(i,prune_access_error);
      if(prune_access_error)
      {
         raw_array_runtime_error=true;
         return false;
      }
      if((uint)prune_timestamp<(uint)prune_cutoff)
      {
         bool time_delete_error=false;
         Srp_TickSpikeRemoveIntAt(sample_ms,i,time_delete_error);
         if(time_delete_error)
         {
            raw_array_runtime_error=true;
            return false;
         }
         bool price_delete_error=false;
         Srp_TickSpikeRemoveDoubleAt(sample_bid,i,price_delete_error);
         if(price_delete_error)
         {
            raw_array_runtime_error=true;
            return false;
         }
      }
   }
   return true;
}

#endif

enum SrpPrePositionPreludeStatus
{
   SRP_PREPOSITION_CONTINUE_TO_FIRST_PASS=0,
   SRP_PREPOSITION_TESTER_SAR_CONTINUATION_OPEN,
   SRP_PREPOSITION_TESTER_SAR_VOLUME_REJECTED,
   SRP_PREPOSITION_TESTER_SAR_MARGIN_REJECTED,
   SRP_PREPOSITION_QUOTE_NOT_READY,
   SRP_PREPOSITION_RAW_ARRAY_RUNTIME_ERROR
};

struct SrpPrePositionPreludeResult
{
   SrpPrePositionPreludeStatus status;
   bool is_tester;
   bool tester_sar_branch;
   bool spike_detected;
   bool raw_array_runtime_error;
   double step26_base_volume;
   double first_normalized_volume;
   double step_tolerance_residual;
   double margin_free;
   double calculated_margin;
   bool order_calc_margin_return;
   int unresolved_route;
};

void Srp_ResetPrePositionPreludeResult(SrpPrePositionPreludeResult &out)
{
   out.status=SRP_PREPOSITION_QUOTE_NOT_READY;
   out.is_tester=false;
   out.tester_sar_branch=false;
   out.spike_detected=false;
   out.raw_array_runtime_error=false;
   out.step26_base_volume=0.0;
   out.first_normalized_volume=0.0;
   out.step_tolerance_residual=0.0;
   out.margin_free=0.0;
   out.calculated_margin=0.0;
   out.order_calc_margin_return=false;
   out.unresolved_route=0;
}

SrpPrePositionPreludeStatus Srp_RunOnTickPrePositionPreludeManaged(
   const bool quote_ready,
   const MqlTick &tick,
   const string runtime_symbol,
   int &last_error_state_9bd10,
   const bool sar_enabled,
   const int lot_mode,
   const double lots,
   const double risk,
   const bool activity_enabled,
   const int activity_period_seconds,
   SrpManagedArrayInt &activity_ms,
   const bool spike_detector_enabled,
   const int spike_window1_seconds,
   const int spike_threshold1_points,
   const int spike_window2_seconds,
   const int spike_threshold2_points,
   const int spike_window3_seconds,
   const int spike_threshold3_points,
   const int spike_cooldown_minutes,
   const double point,
   SrpManagedArrayInt &sample_ms,
   SrpManagedArrayDouble &sample_bid,
   long &cooldown_time_seconds,
   SrpPrePositionPreludeResult &out)
{
   Srp_ResetPrePositionPreludeResult(out);
   if(!quote_ready)
   {
      out.unresolved_route=0x6F5C5;
      return out.status;
   }

   out.is_tester=(MQLInfoInteger(MQL_TESTER)!=0);
   out.tester_sar_branch=(out.is_tester && sar_enabled);

   if(out.tester_sar_branch)
   {

      out.step26_base_volume=Srp_CalculateBaseVolume(
         lot_mode,lots,risk,runtime_symbol);

      out.first_normalized_volume=Srp_QuantizeEntryVolume(
         out.step26_base_volume,runtime_symbol);

      const double chart_minimum=SymbolInfoDouble(NULL,SYMBOL_VOLUME_MIN);
      if(chart_minimum>out.first_normalized_volume)
      {
         out.status=SRP_PREPOSITION_TESTER_SAR_VOLUME_REJECTED;
         out.unresolved_route=0x6FAA1;
         return out.status;
      }
      const double chart_maximum=SymbolInfoDouble(NULL,SYMBOL_VOLUME_MAX);
      if(out.first_normalized_volume>chart_maximum)
      {
         out.status=SRP_PREPOSITION_TESTER_SAR_VOLUME_REJECTED;
         out.unresolved_route=0x6FACB;
         return out.status;
      }
      const double chart_step=SymbolInfoDouble(NULL,SYMBOL_VOLUME_STEP);
      const double divisor=(chart_step==0.0 ? 1.0 : chart_step);
      const double rounded_units=Srp_RoundVolumeUnitsManaged(
         out.first_normalized_volume/divisor);

      const double chart_step_again=SymbolInfoDouble(NULL,SYMBOL_VOLUME_STEP);
      const int units_int=Srp_TruncateVolumeUnits32Managed(rounded_units);
      out.step_tolerance_residual=MathAbs(
         (double)units_int*chart_step_again-out.first_normalized_volume);
      if(out.step_tolerance_residual>1.0e-7)
      {
         out.status=SRP_PREPOSITION_TESTER_SAR_VOLUME_REJECTED;
         out.unresolved_route=0x72B01;
         return out.status;
      }

      out.margin_free=AccountInfoDouble((ENUM_ACCOUNT_INFO_DOUBLE)42);
      out.calculated_margin=0.0;
      out.order_calc_margin_return=OrderCalcMargin(
         ORDER_TYPE_BUY,runtime_symbol,out.first_normalized_volume,
         tick.ask,out.calculated_margin);
      last_error_state_9bd10=GetLastError();
      if(out.margin_free-out.calculated_margin<=0.0 ||
         !out.order_calc_margin_return || last_error_state_9bd10==134)
      {

         Alert("Not enough money on the account!");
         out.status=SRP_PREPOSITION_TESTER_SAR_MARGIN_REJECTED;
         out.unresolved_route=0x72B93;
         return out.status;
      }

      out.status=SRP_PREPOSITION_TESTER_SAR_CONTINUATION_OPEN;
      out.unresolved_route=0x72CC0;
      return out.status;
   }

   if(!Srp_ProcessTickSpikeState(
      out.is_tester,activity_enabled,activity_period_seconds,activity_ms,
      spike_detector_enabled,spike_window1_seconds,spike_threshold1_points,
      spike_window2_seconds,spike_threshold2_points,
      spike_window3_seconds,spike_threshold3_points,
      spike_cooldown_minutes,runtime_symbol,point,
      sample_ms,sample_bid,cooldown_time_seconds,out.spike_detected,
      out.raw_array_runtime_error))
   {
      out.status=SRP_PREPOSITION_RAW_ARRAY_RUNTIME_ERROR;

      out.unresolved_route=0;
      return out.status;
   }

   out.status=SRP_PREPOSITION_CONTINUE_TO_FIRST_PASS;
   return out.status;
}

#endif

#endif // SRP_CLEAN_ONTICK_PRELUDE_MQH
