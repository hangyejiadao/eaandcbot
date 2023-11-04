//+------------------------------------------------------------------+
//|                                               FollowEaServer.mq5 |
//|                                  Copyright 2022, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
//| Expert initialization function                                   |
//+------------------------------------------------------------------+
input int port = 8447; //
#include "../zmq/Include/Zmq/Zmq.mqh"
Context context("helloworld");
Socket socket(context, ZMQ_REP);
int OnInit() {
//--- create timer
   bool connectSuccess = socket.bind("tcp://*:" + port + "");
   if(connectSuccess) {
      ZmqMsg request;
      // Wait for next request from client
      // MetaTrader note: this will block the script thread
      // and if you try to terminate this script, MetaTrader
      // will hang (and crash if you force closing it)
      socket.recv(request);
   }
   return(INIT_SUCCEEDED);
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
   ZmqMsg req("World");
// Send reply back to client
   socket.send(req);
   string msg = req.getData();
   ZmqMsg reply;
   socket.recv(reply);
}
//+------------------------------------------------------------------+
