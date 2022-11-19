//+------------------------------------------------------------------+
//|                                                         demo.mq5 |
//|                                           Copyright 20XX, MyName |
//|                                          https://www.mysite.com/ |
//+------------------------------------------------------------------+



#include "../Include/Shuju.mqh"
#include <Generic\HashMap.mqh>


class A {

};
//+------------------------------------------------------------------+
//| Expert initialization function                                   |
//+------------------------------------------------------------------+
int OnInit() {
   printf("______________");
//ShuJu mshu;
//double a[];
//mshu.MA(a,5,"XAUUSDm",PERIOD_H1,5,0,MODE_SMA,PRICE_CLOSE);
//MqlRates rates[];
//mshu.getrates(rates,10,"XAUUSDm",PERIOD_H1,true);
//for(int i=0; i<=4; i++)
//  {
//   double sum=0;
//   for(int j=i; j<=i+4; j++)
//     {
//      sum += rates[j].close;
//     }
//   double result= sum/5;
//   printf(result);
//  }

//   ShuJu mshu;
//   MqlRates rates[60];
//   mshu.getrates(rates,20,"BTCUSDm",PERIOD_H1,true);
//   ArraySetAsSeries(rates,true);
////+------------------------------------------------------------------+
////|                                                                  |
////+------------------------------------------------------------------+
//
//   ArraySetAsSeries(rates,false);
   CHashMap<long,bool> map;
   map.Add(123,true);
   bool res;
   map.TryGetValue(123,res);

//CHashMap<long,A> test;

   return(INIT_SUCCEEDED);
}






//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
