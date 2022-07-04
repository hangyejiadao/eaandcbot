//+------------------------------------------------------------------+
//|                                           NakeKLineRecommend.mqh |
//|                                  Copyright 2022, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#property copyright "Copyright 2022, MetaQuotes Ltd."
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
class Recommend {
 public:

   string            timeData;
   ENUM_TIMEFRAMES   TimeFrames  [];
   void              RecommendKLineShape();
                     Recommend(string times);

};
//+------------------------------------------------------------------+


//
void Recommend::RecommendKLineShape( ) {
}
//+------------------------------------------------------------------+


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
Recommend::Recommend(string times) {
   string timeStrValue[];
   times.Split(',', timeStrValue);
   long timeIntValue[];
   int size =  timeStrValue.Size();
   timeIntValue.Range(size);
   TimeFrames.Range(size);
   for(int i = 0; i < size; i++) {
      long tmp = StringToInteger( timeStrValue[i]);
      if(tmp == 30) {
         TimeFrames[i] = PERIOD_M30;
      } else if(tmp == 60) {
         TimeFrames[i] = PERIOD_H1;
      } else if(tmp == 240) {
         TimeFrames[i] = PERIOD_H4;
      } else if(tmp == 1440) {
         TimeFrames[i] = PERIOD_D1;
      }
   }
}
//+------------------------------------------------------------------+

//+------------------------------------------------------------------+
