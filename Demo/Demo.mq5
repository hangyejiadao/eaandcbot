//+------------------------------------------------------------------+
//|                                                         Demo.mq5 |
//|                                  Copyright 2022, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
//| Expert initialization function                                   |
//+------------------------------------------------------------------+

#import "Test.dll"
 
#import
int OnInit()
  {
//--- create timer 
   EventSetTimer(60);
   int a= TestA::Taa();
   printf(a);
   return(INIT_SUCCEEDED);
  }
 