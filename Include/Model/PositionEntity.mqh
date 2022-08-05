//+------------------------------------------------------------------+
//|                                                          SuperEa |
//|                                  Copyright 2022, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+

//+------------------------------------------------------------------+
#include <Object.mqh>
class PositionEntity: public CObject {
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
   int               Index;
   string            SymbolStr;
   string            CommentStr;
   PositionEntity  Children[] ;
   int               Compare(const CObject *node, const int mode = 0) const override ;
                     PositionEntity();
                     PositionEntity(const PositionEntity&m);

};

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
PositionEntity::PositionEntity(const PositionEntity &m) {
   Time = m.Time;
   PostionType = m.PostionType;
   Magic = m.Magic;
   Identifier = m.Identifier;
   Volume = m.Volume;
   PriceOpen = m.PriceOpen;
   Sl = m.Sl;
   TP = m.TP;
   PriceCurrent = m.PriceCurrent;
   Profit = m.Profit;
   Index = m.Index;
   SymbolStr = m.SymbolStr;
   CommentStr = m.CommentStr;
//Children = m.Children;
   int size = ArraySize(m.Children);
   ArrayResize(Children, size);
   for(int i = 0; i < size; i++) {
      Children[i] = m.Children[i];
   }
}
//+------------------------------------------------------------------+


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
PositionEntity::PositionEntity( ) {
}
//+------------------------------------------------------------------+
int PositionEntity::Compare(const CObject *node, const int mode = 0)const override {
   PositionEntity *pNode = *node;
   PositionEntity *position = dynamic_cast<PositionEntity*>(pNode);
   if(mode == 0) {
      if(Time < position.Time ) {
         return -1;
      } else if(Time > position.Time) {
         return 1;
      } else {
         return 0;
      }
   }
   return -1;
}

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+

//+------------------------------------------------------------------+
