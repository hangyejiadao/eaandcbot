//+------------------------------------------------------------------+
//|                                                        Timer.mqh |
//|                                           Copyright 20XX, MyName |
//|                                          https://www.mysite.com/ |
//+------------------------------------------------------------------+
#property copyright "Copyright 20XX, MyName"
#property link      "https://www.mysite.com/"
 



int OnInit() {



   EventSetMillisecondTimer(1);
   return INIT_SUCCEEDED;

}


void OnTimer() {

   printf("OnTimer");

}



void OnTick() {

   printf("OnTick");


}
//+------------------------------------------------------------------+
