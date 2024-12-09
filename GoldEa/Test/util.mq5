//+------------------------------------------------------------------+
//|                                                         util.mq5 |
//|                                  Copyright 2023, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#property copyright "Copyright 2023, MetaQuotes Ltd."
#property link      "https://www.mql5.com"
#property version   "1.00"
//+------------------------------------------------------------------+
//| Include                                                          |
//+------------------------------------------------------------------+
#include "../Services/Util.mqh"
//+------------------------------------------------------------------+
#property copyright "Copyright 2017, MetaQuotes Software Corp."
#property link      "https://www.mql5.com"
#property version   "1.00"
#property strict
#import "HttpHelper.dll"
string Post(string,string);
#import

//+------------------------------------------------------------------+
//| Script program start function                                    |
//+------------------------------------------------------------------+
 
//+------------------------------------------------------------------+

//| Initialization function of the expert                            |
//+------------------------------------------------------------------+
int OnInit() {
   string data="{\"msgtype\": \"text\", \"text\": {\"content\": \"ea Hello from MQL!\"}}";
   string re= Post("https://oapi.dingtalk.com/robot/send?access_token=c849b2d550456c23ae3517d978157d4fb5c678c994012f3e855db9eb9a08dc8f",data);


   return(INIT_SUCCEEDED);
  }
//+------------------------------------------------------------------+
