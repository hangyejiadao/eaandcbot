 
//+------------------------------------------------------------------+
//|                                                 HedgeGridEA.mq5  |
//|                    MA-filtered hedged grid strategy for MT5      |
//+------------------------------------------------------------------+
#property copyright "2026"
#property version   "1.00"
#property strict

#include <Trade/Trade.mqh>
#include "GridManager.mqh"

input long               InpMagic                 = 260314;

input ENUM_TIMEFRAMES    InpMATimeframe           = PERIOD_CURRENT;
input int                InpFastMAPeriod          = 20;
input int                InpMidMAPeriod           = 50;
input int                InpSlowMAPeriod          = 100;
input ENUM_MA_METHOD     InpMAMethod              = MODE_EMA;
input ENUM_APPLIED_PRICE InpAppliedPrice          = PRICE_CLOSE;
input bool               InpUseClosedBar          = true;

input double             InpBaseLot               = 0.01;
input double             InpLotMultiplier         = 1.50;
input int                InpGridStepPoints        = 300;
input int                InpTakeProfitPoints      = 300;
input int                InpMaxOrders             = 6;
input bool               InpCloseOppositeOnSignal = true;
input int                InpTradeDeviationPoints  = 30;

enum ENUM_TREND_SIGNAL
  {
   TREND_NONE    = 0,
   TREND_BULLISH = 1,
   TREND_BEARISH = -1
  };

CGridManager g_buyGrid;
CGridManager g_sellGrid;
CTrade       g_trade;

int          g_fastMAHandle = INVALID_HANDLE;
int          g_midMAHandle  = INVALID_HANDLE;
int          g_slowMAHandle = INVALID_HANDLE;
long         g_buyMagic     = 0;
long         g_sellMagic    = 0;

bool CreateIndicators();
void ReleaseIndicators();
bool ReadMAValues(double &fastMA, double &midMA, double &slowMA);
ENUM_TREND_SIGNAL GetTrendSignal();
void CloseGridPositions(const long magic, const ENUM_POSITION_TYPE type);

//+------------------------------------------------------------------+
//| Expert initialization function                                   |
//+------------------------------------------------------------------+
int OnInit()
  {
   if(InpFastMAPeriod <= 0 || InpMidMAPeriod <= 0 || InpSlowMAPeriod <= 0)
     {
      Print("MA periods must be greater than zero.");
      return INIT_PARAMETERS_INCORRECT;
     }

   if(!CreateIndicators())
      return INIT_FAILED;

   if(!(InpFastMAPeriod < InpMidMAPeriod && InpMidMAPeriod < InpSlowMAPeriod))
      Print("Warning: MA periods are not strictly increasing (fast < mid < slow).");

   g_buyMagic  = InpMagic + 1;
   g_sellMagic = InpMagic + 2;

   g_buyGrid.Init(_Symbol, g_buyMagic, GRID_DIRECTION_BUY,
                  InpBaseLot, InpLotMultiplier, InpGridStepPoints,
                  InpTakeProfitPoints, InpMaxOrders);

   g_sellGrid.Init(_Symbol, g_sellMagic, GRID_DIRECTION_SELL,
                   InpBaseLot, InpLotMultiplier, InpGridStepPoints,
                   InpTakeProfitPoints, InpMaxOrders);

   g_trade.SetExpertMagicNumber((int)InpMagic);
   g_trade.SetDeviationInPoints(InpTradeDeviationPoints);

   if(AccountInfoInteger(ACCOUNT_MARGIN_MODE) != ACCOUNT_MARGIN_MODE_RETAIL_HEDGING)
      Print("Warning: Account is not in retail hedging mode; opposite positions may not coexist.");

   return INIT_SUCCEEDED;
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
   const ENUM_TREND_SIGNAL trend = GetTrendSignal();

   if(trend == TREND_BULLISH)
     {
      if(InpCloseOppositeOnSignal)
         CloseGridPositions(g_sellMagic, POSITION_TYPE_SELL);
      g_buyGrid.OnTick();
      return;
     }

   if(trend == TREND_BEARISH)
     {
      if(InpCloseOppositeOnSignal)
         CloseGridPositions(g_buyMagic, POSITION_TYPE_BUY);
      g_sellGrid.OnTick();
      return;
     }
  }

//+------------------------------------------------------------------+
//| Create MA indicator handles                                      |
//+------------------------------------------------------------------+
bool CreateIndicators()
  {
   g_fastMAHandle = iMA(_Symbol, InpMATimeframe, InpFastMAPeriod, 0, InpMAMethod, InpAppliedPrice);
   g_midMAHandle  = iMA(_Symbol, InpMATimeframe, InpMidMAPeriod, 0, InpMAMethod, InpAppliedPrice);
   g_slowMAHandle = iMA(_Symbol, InpMATimeframe, InpSlowMAPeriod, 0, InpMAMethod, InpAppliedPrice);

   if(g_fastMAHandle == INVALID_HANDLE || g_midMAHandle == INVALID_HANDLE || g_slowMAHandle == INVALID_HANDLE)
     {
      Print("Failed to create one or more MA indicator handles.");
      ReleaseIndicators();
      return false;
     }

   return true;
  }

//+------------------------------------------------------------------+
//| Release MA indicator handles                                     |
//+------------------------------------------------------------------+
void ReleaseIndicators()
  {
   if(g_fastMAHandle != INVALID_HANDLE)
     {
      IndicatorRelease(g_fastMAHandle);
      g_fastMAHandle = INVALID_HANDLE;
     }

   if(g_midMAHandle != INVALID_HANDLE)
     {
      IndicatorRelease(g_midMAHandle);
      g_midMAHandle = INVALID_HANDLE;
     }

   if(g_slowMAHandle != INVALID_HANDLE)
     {
      IndicatorRelease(g_slowMAHandle);
      g_slowMAHandle = INVALID_HANDLE;
     }
  }

//+------------------------------------------------------------------+
//| Read MA values for signal generation                             |
//+------------------------------------------------------------------+
bool ReadMAValues(double &fastMA, double &midMA, double &slowMA)
  {
   const int shift = InpUseClosedBar ? 1 : 0;
   double buffer[1];

   if(CopyBuffer(g_fastMAHandle, 0, shift, 1, buffer) != 1)
      return false;
   fastMA = buffer[0];

   if(CopyBuffer(g_midMAHandle, 0, shift, 1, buffer) != 1)
      return false;
   midMA = buffer[0];

   if(CopyBuffer(g_slowMAHandle, 0, shift, 1, buffer) != 1)
      return false;
   slowMA = buffer[0];

   return true;
  }

//+------------------------------------------------------------------+
//| Build MA alignment signal                                        |
//+------------------------------------------------------------------+
ENUM_TREND_SIGNAL GetTrendSignal()
  {
   double fastMA = 0.0;
   double midMA  = 0.0;
   double slowMA = 0.0;

   if(!ReadMAValues(fastMA, midMA, slowMA))
      return TREND_NONE;

   if(fastMA > midMA && midMA > slowMA)
      return TREND_BULLISH;

   if(fastMA < midMA && midMA < slowMA)
      return TREND_BEARISH;

   return TREND_NONE;
  }

//+------------------------------------------------------------------+
//| Close all positions for one side of this EA                      |
//+------------------------------------------------------------------+
void CloseGridPositions(const long magic, const ENUM_POSITION_TYPE type)
  {
   for(int i = PositionsTotal() - 1; i >= 0; --i)
     {
      if(PositionGetSymbol(i) != _Symbol)
         continue;

      const long positionMagic = PositionGetInteger(POSITION_MAGIC);
      if(positionMagic != magic)
         continue;

      const ENUM_POSITION_TYPE positionType = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
      if(positionType != type)
         continue;

      const ulong ticket = (ulong)PositionGetInteger(POSITION_TICKET);
      if(!g_trade.PositionClose(ticket))
        {
         PrintFormat("Position close failed. Ticket=%I64u, retcode=%u, reason=%s",
                     ticket,
                     g_trade.ResultRetcode(),
                     g_trade.ResultRetcodeDescription());
        }
     }
  }
