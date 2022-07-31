//+------------------------------------------------------------------+
//|                                                          SuperEa |
//|                                  Copyright 2022, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+

//+------------------------------------------------------------------+
#include <Object.mqh>
class Position: public CObject {
 public:
   datetime          Time;
   ENUM_POSITION_TYPE  PostionType;
   int               Magic;
   long              Identifier;
   double            Volume;
   double            PriceOpen;
   double            Sl;
   double            TP;
   double            PriceCurrent;
   double            Profit;
   int               index;
   string            symbol;

                     Position();
};
//+------------------------------------------------------------------+


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
Position::Position( ) {
}
//+------------------------------------------------------------------+
