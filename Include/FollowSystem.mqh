//+------------------------------------------------------------------+
//|                                                 FollowSystem.mqh |
//|                                  Copyright 2023, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#property copyright "Copyright 2023, MetaQuotes Ltd."
#property link      "https://www.mql5.com"
//+------------------------------------------------------------------+
//| defines                                                          |
//+------------------------------------------------------------------+
// #define MacrosHello   "Hello, world!"
// #define MacrosYear    2010
//+------------------------------------------------------------------+
//| DLL imports                                                      |
//+------------------------------------------------------------------+
// #import "user32.dll"
//   int      SendMessageA(int hWnd,int Msg,int wParam,int lParam);
// #import "my_expert.dll"
//   int      ExpertRecalculate(int wParam,int lParam);
// #import
//+------------------------------------------------------------------+
//| EX5 imports                                                      |
//+------------------------------------------------------------------+
// #import "stdlib.ex5"
//   string ErrorDescription(int error_code);
// #import
//+------------------------------------------------------------------+


class FollowEaSystem {
public:
   static string            Convert(  const MqlTradeRequest& request,  const MqlTradeResult& result );
                     FollowEaSystem(void);
                    ~FollowEaSystem(void);
};

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
string FollowEaSystem::Convert(
   const MqlTradeRequest& request,
   const MqlTradeResult& result ) {
   string msg = result.retcode + "|" +
                result.deal + "|" +
                result.order + "|" +
                result.volume + "|" +
                result.price + "|" +
                result.bid + "|" +
                result.ask + "|" +
                result.comment + "|" +
                result.request_id + "|" +
                result.retcode_external + "|" +
                request.action + "|" +
                request.magic + "|" +
                request.order + "|" +
                request.symbol + "|" +
                request.volume + "|" +
                request.price + "|" +
                request.stoplimit + "|" +
                IntegerToString(  request.sl ) + "|" +
                request.tp + "|" +
                request.deviation + "|" +
                request.type + "|" +
                request.type_filling + "|" +
                request.type_time + "|" +
                IntegerToString  ( request.expiration) + "|" +
                request.comment + "|" +
                request.position + "|" +
                request.position_by + "|";
   return msg;
}
//+------------------------------------------------------------------+
