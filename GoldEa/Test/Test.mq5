//+------------------------------------------------------------------+
//|                                                     followea.mq5 |
//|                                                         liaohang |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#property copyright "liaohang"
#property link      "https://www.mql5.com"
#property version   "1.00"
//+------------------------------------------------------------------+
//| Script program start function                                    |
//+------------------------------------------------------------------+
#include "../Include/jiaoyiBak.mqh"
void OnStart() {
//---
   double p= Point();
   printf(p);
   JiaoYiBak mjiaoyi;
   double stepvalue= SymbolInfoDouble(_Symbol,SYMBOL_VOLUME_STEP);
   double tickValue1=SymbolInfoDouble(_Symbol,SYMBOL_TRADE_TICK_VALUE);
   double tickSize=SymbolInfoDouble(_Symbol,SYMBOL_TRADE_TICK_SIZE);

//  mjiaoyi.buy(_Symbol,0.01,400,400,"",44);
//  mjiaoyi.Sell(_Symbol,0.01,100,400,400,"",44,10);

   //mjiaoyi.BuyGua(1999,"XAUUSD",1,100,1000,1000,"",12,0);

   mjiaoyi.SellGua(1999,"XAUUSD",1,100,1000,1000,"",12,0);
}
//+------------------------------------------------------------------+
