//+------------------------------------------------------------------+
//| Indicators.mqh                                                   |
//| 模块：指标句柄管理                                                      |
//+------------------------------------------------------------------+
/// @file Indicators.mqh
/// @brief 负责创建、校验与释放策略运行所需的指标句柄。
/// @note 无损提取自 SRP_INDICATOR_HANDLES_MQH。
#ifndef SRP_CLEAN_INDICATORS_MQH
#define SRP_CLEAN_INDICATORS_MQH

#ifndef SRP_INDICATOR_HANDLES_MQH
#define SRP_INDICATOR_HANDLES_MQH

struct SrpIndicatorHandles
{
   int atr;
   int bands_high;
   int bands_low;
   int sar;
};

enum SrpIndicatorStageResult
{
   SRP_INDICATORS_CREATED=0,
   SRP_INDICATORS_ATR_NEGATIVE,
   SRP_INDICATORS_HIGH_BANDS_NEGATIVE,
   SRP_INDICATORS_LOW_BANDS_NEGATIVE,
   SRP_INDICATORS_SAR_NEGATIVE
};

SrpIndicatorStageResult Srp_CreateIndicatorStageManaged(
   const bool enable_atr,const int atr_period,const double sar_step,
   SrpIndicatorHandles &handles)
{
   if(enable_atr)
   {
      handles.atr=iATR(NULL,PERIOD_CURRENT,atr_period);
      if(handles.atr<0)
         return SRP_INDICATORS_ATR_NEGATIVE;
   }

   handles.bands_high=iBands(NULL,PERIOD_CURRENT,20,0,2.0,PRICE_HIGH);
   if(handles.bands_high<0)
      return SRP_INDICATORS_HIGH_BANDS_NEGATIVE;
   handles.bands_low=iBands(NULL,PERIOD_CURRENT,20,0,2.0,PRICE_LOW);
   if(handles.bands_low<0)
      return SRP_INDICATORS_LOW_BANDS_NEGATIVE;
   handles.sar=iSAR(NULL,PERIOD_CURRENT,sar_step,0.2);
   if(handles.sar<0)
      return SRP_INDICATORS_SAR_NEGATIVE;
   return SRP_INDICATORS_CREATED;
}

void Srp_ReleaseIndicatorStageManaged(const SrpIndicatorHandles &handles)
{

   IndicatorRelease(handles.bands_high);
   IndicatorRelease(handles.bands_low);
   IndicatorRelease(handles.sar);
   IndicatorRelease(handles.atr);
}

int Srp_CreateIndicatorStageWithDiagnosticsManaged(
   const bool enable_atr,const int atr_period,const double sar_step,
   SrpIndicatorHandles &handles)
{
   const SrpIndicatorStageResult result=Srp_CreateIndicatorStageManaged(
      enable_atr,atr_period,sar_step,handles);
   if(result==SRP_INDICATORS_CREATED)
      return 0;

   const int error=GetLastError();
   switch(result)
   {
      case SRP_INDICATORS_ATR_NEGATIVE:
         Alert("Error Creating Handles for ATR indicators - error: ",error,"!!");
         break;
      case SRP_INDICATORS_HIGH_BANDS_NEGATIVE:
         Alert("Error Creating Handles for BB 2 indicators - error: ",error,"!!");
         break;
      case SRP_INDICATORS_LOW_BANDS_NEGATIVE:
         Alert("Error Creating Handles for BB 3 indicators - error: ",error,"!!");
         break;
      case SRP_INDICATORS_SAR_NEGATIVE:
         Alert("Error Creating Handles for SAR indicators - error: ",error,"!!");
         break;
   }
   ResetLastError();
   return -1;
}

#endif

#endif // SRP_CLEAN_INDICATORS_MQH
