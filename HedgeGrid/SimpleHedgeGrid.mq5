//+------------------------------------------------------------------+
//|                                              SimpleHedgeGrid.mq5 |
//|                                  Copyright 2026, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026, MetaQuotes Ltd."
#property link      "https://www.mql5.com"
#property version   "1.00"

#include "GridManager.mqh"

// Input parameters
input double   InpBaseLots       = 0.01;     // Base Lot Size
input double   InpMultiplier     = 1.5;      // Lot Multiplier
input int      InpGridStep       = 200;      // Grid Step (points)
input int      InpTakeProfit     = 200;      // Take Profit (points)
input int      InpMaxOrders      = 10;       // Max Orders per side
input long     InpMagicNumber    = 123456;   // Magic Number

// Global objects
CGridManager   *ExtBuyGrid;
CGridManager   *ExtSellGrid;

//+------------------------------------------------------------------+
//| Expert initialization function                                   |
//+------------------------------------------------------------------+
int OnInit()
  {
   // Create grid managers
   ExtBuyGrid = new CGridManager();
   ExtSellGrid = new CGridManager();
   
   // Initialize them
   // Use different magic numbers for buy and sell to keep them completely separate
   // Or use the same magic number but CGridManager filters by direction internally?
   // CGridManager filters by both Magic AND Position Type, so same magic is fine.
   // But to be extra safe and allow manual intervention on one side easily, let's keep one magic.
   // The CGridManager::CountOrders() checks position type, so it handles the separation.
   
   ExtBuyGrid->Init(_Symbol, InpMagicNumber, GRID_DIRECTION_BUY, 
                   InpBaseLots, InpMultiplier, InpGridStep, InpTakeProfit, InpMaxOrders);
                   
   ExtSellGrid->Init(_Symbol, InpMagicNumber, GRID_DIRECTION_SELL, 
                    InpBaseLots, InpMultiplier, InpGridStep, InpTakeProfit, InpMaxOrders);
   
   return(INIT_SUCCEEDED);
  }
//+------------------------------------------------------------------+
//| Expert deinitialization function                                 |
//+------------------------------------------------------------------+
void OnDeinit(const int reason)
  {
   if(ExtBuyGrid != NULL) delete ExtBuyGrid;
   if(ExtSellGrid != NULL) delete ExtSellGrid;
  }
//+------------------------------------------------------------------+
//| Expert tick function                                             |
//+------------------------------------------------------------------+
void OnTick()
  {
   if(ExtBuyGrid != NULL) ExtBuyGrid->OnTick();
   if(ExtSellGrid != NULL) ExtSellGrid->OnTick();
  }
//+------------------------------------------------------------------+
