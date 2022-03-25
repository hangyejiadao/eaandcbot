//+------------------------------------------------------------------+
//|                                                          SuperEa |
//|                                  Copyright 2022, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+

#include  "./json.mqh"
#import  "./lib/SuperEa.dll"
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
class Strategy
  {
public:
   void              Execute(string data);
  };


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void Strategy::Execute(string st)
  {
   JSONParser *parser=new JSONParser();
   JSONValue *jv=parser.parse(st);
   if(jv.isObject())
     {
      JSONObject *jo=jv;
      bool isOpenBuy= jo.getBool("IsOpenBuy");
      bool isOpenSell=jo.getBool("IsOpenSell");
      bool isCloseBuy=jo.getBool("IsCloseBuy");
      bool IsCloseSell=jo.getBool("IsCloseSell");
       JSONObject rsiOverEntity1=    jo.getObject("RsiOverEntity");
      if(isOpenBuy||isOpenSell)
        {
         JSONObject rsiOverEntity=    jo.getObject("RsiOverEntity");
        }
     }
  }
//+------------------------------------------------------------------+
