//+------------------------------------------------------------------+
//|                                                        GoldHedge |
//|                                  Copyright 2024, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#include "../Include/JiaoyiUtil.mqh"
 
class MoveStrategy {
public:

   MoveStrategy(void);
   ~MoveStrategy(void);
   void Execute();

};
//+------------------------------------------------------------------+
MoveStrategy::MoveStrategy(void) {


}


MoveStrategy::~MoveStrategy(void) {


}
//+------------------------------------------------------------------+



void MoveStrategy::Execute(void) {
     
    JiaoyiUtil::CloseOrderById(ulong id)
}
//+------------------------------------------------------------------+
