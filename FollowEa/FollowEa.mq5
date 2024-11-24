              ,              ,..//+------------------------------------------------------------------+
//|                                                     FollowEa.mq5 |
//|                                  Copyright 2022, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
//| Expert initialization function                                   |
//+------------------------------------------------------------------+
input int port = 8888; //
#include "../zmq/Include/Zmq/Zmq.mqh"
int OnInit() {
//--- create timer
   Context context("helloworld");
   Socket socket(context, ZMQ_REP);
   socket.bind("tcp://*:" + port + "");
   while(!IsStopped()) {
   ZmqMsg request;
   // Wait for next request from client
   // MetaTrader note: this will block the script thread
   // and if you try to terminate this script, MetaTrader
   // will hang (and crash if you force closing it)
   socket.recv(request);
      Print("Receive Hello");
      Sleep(1000);
      ZmqMsg reply("World");
      // Send reply back to client
      socket.send(reply);
   }
   EventSetMillisecondTimer(0);
//---
   return(INIT_SUCCEEDED);
}
//+------------------------------------------------------------------+
//| Expert deinitialization function                                 |
//+------------------------------------------------------------------+
void OnDeinit(const int reason) {
//--- destroy timer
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
//---
}
//+------------------------------------------------------------------+
