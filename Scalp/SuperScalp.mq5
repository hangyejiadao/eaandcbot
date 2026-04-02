#property copyright "Codex"
#property link      "https://openai.com"
#property version   "1.00"
#property strict
#property description "SuperScalp: trend pullback scalping EA for M1/M5 charts"
#include <Trade\Trade.mqh>
enum LotSizingMode
  {
   LOT_FIXED=0,
   LOT_BY_RISK=1
  };
input string   TradingSection           = "=== Trading ===";
input bool     AllowBuy                 = true;
input bool     AllowSell                = true;
input long     MagicNumber              = 260402;
input int      SlippagePoints           = 10;
input int      MaxSpreadPoints          = 25;
input int      MaxTradesPerDay          = 8;
input int      SessionStartHour         = 7;
input int      SessionEndHour           = 22;
input string   SignalSection            = "=== Signal ===";
input ENUM_TIMEFRAMES TrendTimeframe    = PERIOD_M5;
input int      FastMAPeriod             = 8;
input int      SlowMAPeriod             = 21;
input int      RSIPeriod                = 7;
input int      ATRPeriod                = 14;
input double   BuyRSIMin                = 52.0;
input double   BuyRSIMax                = 72.0;
input double   SellRSIMin               = 28.0;
input double   SellRSIMax               = 48.0;
input double   MinBodyAtrRatio          = 0.18;
input int      PullbackTolerancePoints  = 5;
input string   RiskSection              = "=== Risk ===";
input LotSizingMode VolumeMode          = LOT_FIXED;
input double   FixedLots                = 0.10;
input double   RiskPercent              = 1.00;
input double   StopAtrMultiplier        = 1.20;
input double   TakeProfitRR             = 1.30;
input int      StopBufferPoints         = 20;
input int      MinStopPoints            = 80;
input int      MaxHoldBars              = 10;
input string   ManagementSection        = "=== Position Management ===";
input bool     EnableBreakEven          = true;
input int      BreakEvenTriggerPoints   = 80;
input int      BreakEvenLockPoints      = 10;
input bool     EnableTrailing           = true;
input int      TrailStartPoints         = 120;
input double   TrailAtrMultiplier       = 1.00;
input bool     CloseOnOppositeSignal    = true;
CTrade trade;
int      g_fastHandle       = INVALID_HANDLE;
int      g_slowHandle       = INVALID_HANDLE;
int      g_trendFastHandle  = INVALID_HANDLE;
int      g_trendSlowHandle  = INVALID_HANDLE;
int      g_rsiHandle        = INVALID_HANDLE;
int      g_atrHandle        = INVALID_HANDLE;
datetime g_lastBarTime      = 0;
bool     CreateIndicators();
void     ReleaseIndicators();
bool     IsNewBar();
bool     CanTradeNow();
bool     IsInsideSession();
int      CountTodayEntries();
int      GetSignal();
bool     ReadSignalContext(MqlRates &rates[],double &fastMa[],double &slowMa[],double &trendFast[],double &trendSlow[],double &rsi[],double &atr[]);
bool     HasManagedPosition();
bool     ExecuteEntry(ENUM_ORDER_TYPE orderType);
double   CalculateStopDistancePoints(ENUM_ORDER_TYPE orderType,MqlRates &rates[],double atrValue);
double   CalculateVolume(double stopPoints);
double   NormalizeVolume(double volume);
int      VolumeDigitsFromStep(double step);
double   BrokerMinStopPoints();
double   CurrentSpreadPoints();
bool     BuildOrderPrices(ENUM_ORDER_TYPE orderType,double stopPoints,double &sl,double &tp);
void     ManagePositions();
bool     ShouldImproveStop(ENUM_POSITION_TYPE positionType,double currentSl,double candidateSl);
void     CloseExpiredPositions();
void     CloseOppositePositions(int signal);
double   GetCurrentAtrValue();
//+------------------------------------------------------------------+
//| Expert initialization function                                   |
//+------------------------------------------------------------------+
int OnInit()
  {
   trade.SetExpertMagicNumber(MagicNumber);
   trade.SetDeviationInPoints(SlippagePoints);
   if(!CreateIndicators())
      return(INIT_FAILED);
   Print("SuperScalp initialized on ",_Symbol," ",EnumToString((ENUM_TIMEFRAMES)_Period));
   return(INIT_SUCCEEDED);
  }
//+------------------------------------------------------------------+
//| Expert deinitialization function                                 |
//+------------------------------------------------------------------+
void OnDeinit(const int reason)
  {
   ReleaseIndicators();
  }
//+------------------------------------------------------------------+
//| Expert tick function                                             |
//+------------------------------------------------------------------+
void OnTick()
  {
   ManagePositions();
   CloseExpiredPositions();
   if(!IsNewBar())
      return;
   int signal=GetSignal();
   if(HasManagedPosition())
     {
      if(CloseOnOppositeSignal)
         CloseOppositePositions(signal);
      return;
     }
   if(!CanTradeNow())
      return;
   if(signal==1 && AllowBuy)
      ExecuteEntry(ORDER_TYPE_BUY);
   else if(signal==-1 && AllowSell)
      ExecuteEntry(ORDER_TYPE_SELL);
  }
//+------------------------------------------------------------------+
//| Create indicator handles                                         |
//+------------------------------------------------------------------+
bool CreateIndicators()
  {
   g_fastHandle=iMA(_Symbol,PERIOD_CURRENT,FastMAPeriod,0,MODE_EMA,PRICE_CLOSE);
   g_slowHandle=iMA(_Symbol,PERIOD_CURRENT,SlowMAPeriod,0,MODE_EMA,PRICE_CLOSE);
   g_trendFastHandle=iMA(_Symbol,TrendTimeframe,FastMAPeriod,0,MODE_EMA,PRICE_CLOSE);
   g_trendSlowHandle=iMA(_Symbol,TrendTimeframe,SlowMAPeriod,0,MODE_EMA,PRICE_CLOSE);
   g_rsiHandle=iRSI(_Symbol,PERIOD_CURRENT,RSIPeriod,PRICE_CLOSE);
   g_atrHandle=iATR(_Symbol,PERIOD_CURRENT,ATRPeriod);
   if(g_fastHandle==INVALID_HANDLE ||
      g_slowHandle==INVALID_HANDLE ||
      g_trendFastHandle==INVALID_HANDLE ||
      g_trendSlowHandle==INVALID_HANDLE ||
      g_rsiHandle==INVALID_HANDLE ||
      g_atrHandle==INVALID_HANDLE)
     {
      Print("Failed to create indicator handles");
      ReleaseIndicators();
      return false;
     }
   return true;
  }
//+------------------------------------------------------------------+
//| Release indicator handles                                        |
//+------------------------------------------------------------------+
void ReleaseIndicators()
  {
   if(g_fastHandle!=INVALID_HANDLE)
      IndicatorRelease(g_fastHandle);
   if(g_slowHandle!=INVALID_HANDLE)
      IndicatorRelease(g_slowHandle);
   if(g_trendFastHandle!=INVALID_HANDLE)
      IndicatorRelease(g_trendFastHandle);
   if(g_trendSlowHandle!=INVALID_HANDLE)
      IndicatorRelease(g_trendSlowHandle);
   if(g_rsiHandle!=INVALID_HANDLE)
      IndicatorRelease(g_rsiHandle);
   if(g_atrHandle!=INVALID_HANDLE)
      IndicatorRelease(g_atrHandle);
   g_fastHandle=INVALID_HANDLE;
   g_slowHandle=INVALID_HANDLE;
   g_trendFastHandle=INVALID_HANDLE;
   g_trendSlowHandle=INVALID_HANDLE;
   g_rsiHandle=INVALID_HANDLE;
   g_atrHandle=INVALID_HANDLE;
  }
//+------------------------------------------------------------------+
//| Detect new bar                                                   |
//+------------------------------------------------------------------+
bool IsNewBar()
  {
   MqlRates rates[];
   ArraySetAsSeries(rates,true);
   if(CopyRates(_Symbol,PERIOD_CURRENT,0,1,rates)!=1)
      return false;
   if(rates[0].time!=g_lastBarTime)
     {
      g_lastBarTime=rates[0].time;
      return true;
     }
   return false;
  }
//+------------------------------------------------------------------+
//| Determine if EA may open new trades                              |
//+------------------------------------------------------------------+
bool CanTradeNow()
  {
   if(!MQLInfoInteger(MQL_TRADE_ALLOWED) || !TerminalInfoInteger(TERMINAL_TRADE_ALLOWED))
      return false;
   if((ENUM_SYMBOL_TRADE_MODE)SymbolInfoInteger(_Symbol,SYMBOL_TRADE_MODE)==SYMBOL_TRADE_MODE_DISABLED)
      return false;
   if(!IsInsideSession())
      return false;
   if(CurrentSpreadPoints()>MaxSpreadPoints)
      return false;
   if(CountTodayEntries()>=MaxTradesPerDay)
      return false;
   return true;
  }
//+------------------------------------------------------------------+
//| Check session                                                    |
//+------------------------------------------------------------------+
bool IsInsideSession()
  {
   if(SessionStartHour==SessionEndHour)
      return true;
   MqlDateTime nowStruct;
   TimeToStruct(TimeCurrent(),nowStruct);
   int currentHour=nowStruct.hour;
   if(SessionStartHour<SessionEndHour)
      return (currentHour>=SessionStartHour && currentHour<SessionEndHour);
   return (currentHour>=SessionStartHour || currentHour<SessionEndHour);
  }
//+------------------------------------------------------------------+
//| Count today's entries                                            |
//+------------------------------------------------------------------+
int CountTodayEntries()
  {
   MqlDateTime nowStruct;
   TimeToStruct(TimeCurrent(),nowStruct);
   nowStruct.hour=0;
   nowStruct.min=0;
   nowStruct.sec=0;
   datetime dayStart=StructToTime(nowStruct);
   if(!HistorySelect(dayStart,TimeCurrent()))
      return 0;
   int total=HistoryDealsTotal();
   int count=0;
   for(int i=0;i<total;i++)
     {
      ulong ticket=HistoryDealGetTicket(i);
      if(ticket==0)
         continue;
      if(HistoryDealGetString(ticket,DEAL_SYMBOL)!=_Symbol)
         continue;
      if((long)HistoryDealGetInteger(ticket,DEAL_MAGIC)!=MagicNumber)
         continue;
      if((ENUM_DEAL_ENTRY)HistoryDealGetInteger(ticket,DEAL_ENTRY)!=DEAL_ENTRY_IN)
         continue;
      count++;
     }
   return count;
  }
//+------------------------------------------------------------------+
//| Gather data for the signal                                       |
//+------------------------------------------------------------------+
bool ReadSignalContext(MqlRates &rates[],double &fastMa[],double &slowMa[],double &trendFast[],double &trendSlow[],double &rsi[],double &atr[])
  {
   ArraySetAsSeries(rates,true);
   ArraySetAsSeries(fastMa,true);
   ArraySetAsSeries(slowMa,true);
   ArraySetAsSeries(trendFast,true);
   ArraySetAsSeries(trendSlow,true);
   ArraySetAsSeries(rsi,true);
   ArraySetAsSeries(atr,true);
   if(CopyRates(_Symbol,PERIOD_CURRENT,0,5,rates)<4)
      return false;
   if(CopyBuffer(g_fastHandle,0,0,5,fastMa)<4)
      return false;
   if(CopyBuffer(g_slowHandle,0,0,5,slowMa)<4)
      return false;
   if(CopyBuffer(g_trendFastHandle,0,0,4,trendFast)<3)
      return false;
   if(CopyBuffer(g_trendSlowHandle,0,0,4,trendSlow)<3)
      return false;
   if(CopyBuffer(g_rsiHandle,0,0,4,rsi)<3)
      return false;
   if(CopyBuffer(g_atrHandle,0,0,4,atr)<3)
      return false;
   return true;
  }
//+------------------------------------------------------------------+
//| Return trading signal                                            |
//+------------------------------------------------------------------+
int GetSignal()
  {
   MqlRates rates[];
   double fastMa[];
   double slowMa[];
   double trendFast[];
   double trendSlow[];
   double rsi[];
   double atr[];
   if(!ReadSignalContext(rates,fastMa,slowMa,trendFast,trendSlow,rsi,atr))
      return 0;
   double body=MathAbs(rates[1].close-rates[1].open);
   double atrValue=atr[1];
   double touchTolerance=PullbackTolerancePoints*_Point;
   if(atrValue<=0.0)
      return 0;
   bool upTrend=(trendFast[1]>trendSlow[1] && trendFast[1]>trendFast[2]);
   bool downTrend=(trendFast[1]<trendSlow[1] && trendFast[1]<trendFast[2]);
   bool buySignal=
      upTrend &&
      fastMa[1]>slowMa[1] &&
      fastMa[1]>fastMa[2] &&
      rates[2].low<=fastMa[2]+touchTolerance &&
      rates[1].close>fastMa[1] &&
      rates[1].close>rates[1].open &&
      rates[1].high>rates[2].high &&
      rsi[1]>=BuyRSIMin &&
      rsi[1]<=BuyRSIMax &&
      body>=atrValue*MinBodyAtrRatio;
   bool sellSignal=
      downTrend &&
      fastMa[1]<slowMa[1] &&
      fastMa[1]<fastMa[2] &&
      rates[2].high>=fastMa[2]-touchTolerance &&
      rates[1].close<fastMa[1] &&
      rates[1].close<rates[1].open &&
      rates[1].low<rates[2].low &&
      rsi[1]>=SellRSIMin &&
      rsi[1]<=SellRSIMax &&
      body>=atrValue*MinBodyAtrRatio;
   if(buySignal)
      return 1;
   if(sellSignal)
      return -1;
   return 0;
  }
//+------------------------------------------------------------------+
//| Check whether the EA already manages a position                  |
//+------------------------------------------------------------------+
bool HasManagedPosition()
  {
   for(int i=PositionsTotal()-1;i>=0;i--)
     {
      ulong ticket=PositionGetTicket(i);
      if(ticket==0)
         continue;
      if(!PositionSelectByTicket(ticket))
         continue;
      if(PositionGetString(POSITION_SYMBOL)==_Symbol &&
         (long)PositionGetInteger(POSITION_MAGIC)==MagicNumber)
         return true;
     }
   return false;
  }
//+------------------------------------------------------------------+
//| Execute market order                                             |
//+------------------------------------------------------------------+
bool ExecuteEntry(ENUM_ORDER_TYPE orderType)
  {
   MqlRates rates[];
   double fastMa[];
   double slowMa[];
   double trendFast[];
   double trendSlow[];
   double rsi[];
   double atr[];
   if(!ReadSignalContext(rates,fastMa,slowMa,trendFast,trendSlow,rsi,atr))
      return false;
   double stopPoints=CalculateStopDistancePoints(orderType,rates,atr[1]);
   if(stopPoints<=0.0)
      return false;
   double volume=CalculateVolume(stopPoints);
   if(volume<=0.0)
     {
      Print("Volume calculation returned 0");
      return false;
     }
   double sl=0.0;
   double tp=0.0;
   if(!BuildOrderPrices(orderType,stopPoints,sl,tp))
      return false;
   bool result=false;
   string comment=(orderType==ORDER_TYPE_BUY ? "SuperScalp Buy" : "SuperScalp Sell");
   if(orderType==ORDER_TYPE_BUY)
      result=trade.Buy(volume,_Symbol,0.0,sl,tp,comment);
   else
      result=trade.Sell(volume,_Symbol,0.0,sl,tp,comment);
   if(!result)
     {
      Print("Order failed. Retcode=",trade.ResultRetcode(),
            " Description=",trade.ResultRetcodeDescription(),
            " SL=",DoubleToString(sl,_Digits),
            " TP=",DoubleToString(tp,_Digits),
            " Lots=",DoubleToString(volume,2));
      return false;
     }
   Print(comment," opened. Ticket=",trade.ResultOrder(),
         " Lots=",DoubleToString(volume,2),
         " StopPoints=",DoubleToString(stopPoints,1));
   return true;
  }
//+------------------------------------------------------------------+
//| Calculate stop distance from structure and ATR                   |
//+------------------------------------------------------------------+
double CalculateStopDistancePoints(ENUM_ORDER_TYPE orderType,MqlRates &rates[],double atrValue)
  {
   double entryPrice=(orderType==ORDER_TYPE_BUY ? SymbolInfoDouble(_Symbol,SYMBOL_ASK) : SymbolInfoDouble(_Symbol,SYMBOL_BID));
   double atrPoints=atrValue/_Point;
   double structuralPoints=0.0;
   if(orderType==ORDER_TYPE_BUY)
     {
      double swingLow=MathMin(rates[1].low,MathMin(rates[2].low,rates[3].low));
      structuralPoints=(entryPrice-swingLow)/_Point+StopBufferPoints;
     }
   else
     {
      double swingHigh=MathMax(rates[1].high,MathMax(rates[2].high,rates[3].high));
      structuralPoints=(swingHigh-entryPrice)/_Point+StopBufferPoints;
     }
   double minAllowed=MathMax(MinStopPoints,BrokerMinStopPoints());
   double stopPoints=MathMax(minAllowed,MathMax(structuralPoints,atrPoints*StopAtrMultiplier));
   return stopPoints;
  }
//+------------------------------------------------------------------+
//| Calculate lot size                                               |
//+------------------------------------------------------------------+
double CalculateVolume(double stopPoints)
  {
   if(stopPoints<=0.0)
      return 0.0;
   if(VolumeMode==LOT_FIXED || RiskPercent<=0.0)
      return NormalizeVolume(FixedLots);
   double tickValue=SymbolInfoDouble(_Symbol,SYMBOL_TRADE_TICK_VALUE);
   double tickSize=SymbolInfoDouble(_Symbol,SYMBOL_TRADE_TICK_SIZE);
   if(tickValue<=0.0 || tickSize<=0.0)
      return NormalizeVolume(FixedLots);
   double moneyPerPointPerLot=tickValue*(_Point/tickSize);
   if(moneyPerPointPerLot<=0.0)
      return NormalizeVolume(FixedLots);
   double riskMoney=AccountInfoDouble(ACCOUNT_BALANCE)*(RiskPercent/100.0);
   double lots=riskMoney/(stopPoints*moneyPerPointPerLot);
   return NormalizeVolume(lots);
  }
//+------------------------------------------------------------------+
//| Normalize lots to broker constraints                             |
//+------------------------------------------------------------------+
double NormalizeVolume(double volume)
  {
   double minLot=SymbolInfoDouble(_Symbol,SYMBOL_VOLUME_MIN);
   double maxLot=SymbolInfoDouble(_Symbol,SYMBOL_VOLUME_MAX);
   double step=SymbolInfoDouble(_Symbol,SYMBOL_VOLUME_STEP);
   if(step<=0.0)
      return 0.0;
   volume=MathMax(minLot,MathMin(maxLot,volume));
   volume=MathFloor(volume/step)*step;
   volume=NormalizeDouble(volume,VolumeDigitsFromStep(step));
   if(volume<minLot)
      volume=minLot;
   return volume;
  }
//+------------------------------------------------------------------+
//| Lot precision helper                                             |
//+------------------------------------------------------------------+
int VolumeDigitsFromStep(double step)
  {
   int digits=0;
   while(step<1.0 && digits<8)
     {
      step*=10.0;
      digits++;
      if(MathAbs(step-MathRound(step))<0.0000001)
         break;
     }
   return digits;
  }
//+------------------------------------------------------------------+
//| Broker stop distance in points                                   |
//+------------------------------------------------------------------+
double BrokerMinStopPoints()
  {
   double stopLevel=(double)SymbolInfoInteger(_Symbol,SYMBOL_TRADE_STOPS_LEVEL);
   double freezeLevel=(double)SymbolInfoInteger(_Symbol,SYMBOL_TRADE_FREEZE_LEVEL);
   return MathMax(stopLevel,freezeLevel)+2.0;
  }
//+------------------------------------------------------------------+
//| Current spread in points                                         |
//+------------------------------------------------------------------+
double CurrentSpreadPoints()
  {
   double ask=SymbolInfoDouble(_Symbol,SYMBOL_ASK);
   double bid=SymbolInfoDouble(_Symbol,SYMBOL_BID);
   return (ask-bid)/_Point;
  }
//+------------------------------------------------------------------+
//| Build SL / TP prices                                             |
//+------------------------------------------------------------------+
bool BuildOrderPrices(ENUM_ORDER_TYPE orderType,double stopPoints,double &sl,double &tp)
  {
   double ask=SymbolInfoDouble(_Symbol,SYMBOL_ASK);
   double bid=SymbolInfoDouble(_Symbol,SYMBOL_BID);
   double price=(orderType==ORDER_TYPE_BUY ? ask : bid);
   double adjustedStop=MathMax(stopPoints,BrokerMinStopPoints());
   double takePoints=MathMax(adjustedStop*TakeProfitRR,BrokerMinStopPoints());
   if(orderType==ORDER_TYPE_BUY)
     {
      sl=NormalizeDouble(price-adjustedStop*_Point,_Digits);
      tp=NormalizeDouble(price+takePoints*_Point,_Digits);
     }
   else
     {
      sl=NormalizeDouble(price+adjustedStop*_Point,_Digits);
      tp=NormalizeDouble(price-takePoints*_Point,_Digits);
     }
   return true;
  }
//+------------------------------------------------------------------+
//| Manage open positions                                            |
//+------------------------------------------------------------------+
void ManagePositions()
  {
   double atrValue=GetCurrentAtrValue();
   double minStopDistance=BrokerMinStopPoints()*_Point;
   double bid=SymbolInfoDouble(_Symbol,SYMBOL_BID);
   double ask=SymbolInfoDouble(_Symbol,SYMBOL_ASK);
   for(int i=PositionsTotal()-1;i>=0;i--)
     {
      ulong ticket=PositionGetTicket(i);
      if(ticket==0)
         continue;
      if(!PositionSelectByTicket(ticket))
         continue;
      if(PositionGetString(POSITION_SYMBOL)!=_Symbol)
         continue;
      if((long)PositionGetInteger(POSITION_MAGIC)!=MagicNumber)
         continue;
      ENUM_POSITION_TYPE positionType=(ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
      double openPrice=PositionGetDouble(POSITION_PRICE_OPEN);
      double currentSl=PositionGetDouble(POSITION_SL);
      double currentTp=PositionGetDouble(POSITION_TP);
      double currentPrice=(positionType==POSITION_TYPE_BUY ? bid : ask);
      double profitPoints=(positionType==POSITION_TYPE_BUY ? currentPrice-openPrice : openPrice-currentPrice)/_Point;
      double newSl=currentSl;
      bool shouldModify=false;
      if(EnableBreakEven && profitPoints>=BreakEvenTriggerPoints)
        {
         double breakeven=(positionType==POSITION_TYPE_BUY ? openPrice+BreakEvenLockPoints*_Point : openPrice-BreakEvenLockPoints*_Point);
         if(ShouldImproveStop(positionType,newSl,breakeven))
           {
            newSl=breakeven;
            shouldModify=true;
           }
        }
      if(EnableTrailing && atrValue>0.0 && profitPoints>=TrailStartPoints)
        {
         double trailDistance=atrValue*TrailAtrMultiplier;
         double candidate=(positionType==POSITION_TYPE_BUY ? currentPrice-trailDistance : currentPrice+trailDistance);
         if(ShouldImproveStop(positionType,newSl,candidate))
           {
            newSl=candidate;
            shouldModify=true;
           }
        }
      if(!shouldModify)
         continue;
      if(positionType==POSITION_TYPE_BUY)
        {
         double maxBuySl=currentPrice-minStopDistance;
         newSl=MathMin(newSl,maxBuySl);
         if(currentSl!=0.0 && newSl<=currentSl+_Point)
            continue;
        }
      else
        {
         double minSellSl=currentPrice+minStopDistance;
         newSl=MathMax(newSl,minSellSl);
         if(currentSl!=0.0 && newSl>=currentSl-_Point)
            continue;
        }
      newSl=NormalizeDouble(newSl,_Digits);
      if(!trade.PositionModify(ticket,newSl,currentTp))
         Print("Failed to modify position #",ticket," Retcode=",trade.ResultRetcode()," ",trade.ResultRetcodeDescription());
     }
  }
//+------------------------------------------------------------------+
//| Check if new stop is better than current                         |
//+------------------------------------------------------------------+
bool ShouldImproveStop(ENUM_POSITION_TYPE positionType,double currentSl,double candidateSl)
  {
   if(candidateSl<=0.0)
      return false;
   if(positionType==POSITION_TYPE_BUY)
      return (currentSl==0.0 || candidateSl>currentSl+_Point);
   return (currentSl==0.0 || candidateSl<currentSl-_Point);
  }
//+------------------------------------------------------------------+
//| Close positions held for too many bars                           |
//+------------------------------------------------------------------+
void CloseExpiredPositions()
  {
   if(MaxHoldBars<=0)
      return;
   for(int i=PositionsTotal()-1;i>=0;i--)
     {
      ulong ticket=PositionGetTicket(i);
      if(ticket==0)
         continue;
      if(!PositionSelectByTicket(ticket))
         continue;
      if(PositionGetString(POSITION_SYMBOL)!=_Symbol)
         continue;
      if((long)PositionGetInteger(POSITION_MAGIC)!=MagicNumber)
         continue;
      datetime openTime=(datetime)PositionGetInteger(POSITION_TIME);
      int barsHeld=iBarShift(_Symbol,PERIOD_CURRENT,openTime,false);
      if(barsHeld>=MaxHoldBars)
        {
         if(!trade.PositionClose(ticket))
            Print("Failed to close expired position #",ticket," Retcode=",trade.ResultRetcode()," ",trade.ResultRetcodeDescription());
        }
     }
  }
//+------------------------------------------------------------------+
//| Close on opposite signal                                         |
//+------------------------------------------------------------------+
void CloseOppositePositions(int signal)
  {
   if(signal==0)
      return;
   for(int i=PositionsTotal()-1;i>=0;i--)
     {
      ulong ticket=PositionGetTicket(i);
      if(ticket==0)
         continue;
      if(!PositionSelectByTicket(ticket))
         continue;
      if(PositionGetString(POSITION_SYMBOL)!=_Symbol)
         continue;
      if((long)PositionGetInteger(POSITION_MAGIC)!=MagicNumber)
         continue;
      ENUM_POSITION_TYPE positionType=(ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
      if((positionType==POSITION_TYPE_BUY && signal<0) ||
         (positionType==POSITION_TYPE_SELL && signal>0))
        {
         if(!trade.PositionClose(ticket))
            Print("Failed to close opposite position #",ticket," Retcode=",trade.ResultRetcode()," ",trade.ResultRetcodeDescription());
        }
     }
  }
//+------------------------------------------------------------------+
//| Get latest ATR                                                   |
//+------------------------------------------------------------------+
double GetCurrentAtrValue()
  {
   double atr[];
   ArraySetAsSeries(atr,true);
   int copied=CopyBuffer(g_atrHandle,0,0,2,atr);
   if(copied<=0)
      return 0.0;
   if(copied>1 && atr[0]<=0.0)
      return atr[1];
   return atr[0];
  }