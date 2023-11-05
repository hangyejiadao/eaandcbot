//+------------------------------------------------------------------+
//|                                               FollowEaServer.mq5 |
//|                                  Copyright 2022, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
//| Expert initialization function                                   |
//+------------------------------------------------------------------+
input int port = 8901; //
#include "../zmq/Include/Zmq/Zmq.mqh"
#include "./Ui.mqh"
Context context("helloworld");
Socket socket(context, ZMQ_REP);
int OnInit() {
//--- create timer
   UI::Show( );
   return(INIT_SUCCEEDED);
   bool connectSuccess = socket.bind("tcp://*:" + port + "");
   if(connectSuccess) {
      ZmqMsg request;
      // Wait for next request from client
      // MetaTrader note: this will block the script thread
      // and if you try to terminate this script, MetaTrader
      // will hang (and crash if you force closing it)
      socket.recv(request);
      string re = request.getData();
      printf(re);
   }
   int index = 1;
   while(true) {
      ZmqMsg req(IntegerToString(index));
      printf(index);
      socket.send(req);
      string msga = req.getData();
      ZmqMsg reply;
      socket.recv(reply);
      // printf(reply.getData());
      index++;
   }

}
//+------------------------------------------------------------------+
//| Expert deinitialization function                                 |
//+------------------------------------------------------------------+
void OnDeinit(const int reason) {
//--- destroy timer
   socket.unbind("tcp://*:" + port + "");
   EventKillTimer();
}
//+------------------------------------------------------------------+
//| Expert tick function                                             |
//+------------------------------------------------------------------+
void OnTick() {
//---
}
//+------------------------------------------------------------------+
//| Timer function                                                   |
//+------------------------------------------------------------------+
void OnTimer() {
//---
}


//+------------------------------------------------------------------+
//| Trade function                                                   |
//+------------------------------------------------------------------+
void OnTrade() {
//---
}
//+------------------------------------------------------------------+
//| TradeTransaction function                                        |
//+------------------------------------------------------------------+
void OnTradeTransaction(const MqlTradeTransaction& trans,
                        const MqlTradeRequest& request,
                        const MqlTradeResult& result) {
   if(result.comment == "ok") {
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
                   request.sl + "|" +
                   request.tp + "|" +
                   request.deviation + "|" +
                   request.type + "|" +
                   request.type_filling + "|" +
                   request.type_time + "|" +
                   request.expiration + "|" +
                   request.comment + "|" +
                   request.position + "|" +
                   request.position_by + "|";
      ZmqMsg req(msg);
// Send reply back to client
      socket.send(req);
      string msga = req.getData();
      ZmqMsg reply;
      socket.recv(reply);
   }
}
//+------------------------------------------------------------------+
