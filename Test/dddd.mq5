//+------------------------------------------------------------------+
//|                                                         dddd.mq5 |
//|                                  Copyright 2025, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#property copyright "Copyright 2025, MetaQuotes Ltd."
#property link      "https://www.mql5.com"
#property version   "1.00"
//+------------------------------------------------------------------+
//| Expert initialization function                                   |
//+------------------------------------------------------------------+
int OnInit() {
//---
return 0;
}
//+------------------------------------------------------------------+
//| Expert deinitialization function                                 |
//+------------------------------------------------------------------+
void OnDeinit(const int reason) {
//---

}

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
int CountDeals(datetime fromTime, datetime toTime, string symbol = NULL, long magic = -1) {
   if(!HistorySelect(fromTime, toTime))
      return 0;

   int total = HistoryDealsTotal();
   int count = 0;

   for(int i = 0; i < total; i++) {
      ulong ticket = HistoryDealGetTicket(i);
      if(ticket == 0)
         continue;

      if(symbol != NULL && symbol != "" &&
            HistoryDealGetString(ticket, DEAL_SYMBOL) != symbol)
         continue;

      if(magic != -1 &&
            HistoryDealGetInteger(ticket, DEAL_MAGIC) != magic)
         continue;

      long entry = HistoryDealGetInteger(ticket, DEAL_ENTRY);

// 只统计进场成交；如果平仓也算，就去掉这段过滤
      if(entry != DEAL_ENTRY_IN)
         continue;

      count++;
   }

   return count;
}
//+------------------------------------------------------------------+
//| Expert tick function                                             |
//+------------------------------------------------------------------+
void OnTick() {
//---
   datetime _start= TimeCurrent();
   _start-=11*3600;
   int a= CountDeals(_start,TimeCurrent(),NULL,10);
//---
  
}
//+------------------------------------------------------------------+
//| Tester function                                                  |
//+------------------------------------------------------------------+
double OnTester() {
//---
   double ret=0.0;
//---

//---
   return(ret);
}
//+------------------------------------------------------------------+
