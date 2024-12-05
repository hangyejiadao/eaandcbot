//+------------------------------------------------------------------+
//|                                                        GoldHedge |
//|                                  Copyright 2024, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#include "../Include/JiaoyiUtil.mqh"
#include "./GoldHedgeInput.mqh"
class MoveStrategy {

public:
   GoldHedgeInput mhedgeInput;
   MoveStrategy(void);
   ~MoveStrategy(void);
   void SetInput(GoldHedgeInput&);
   void Execute();

};
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void MoveStrategy::SetInput(GoldHedgeInput &m) {
   mhedgeInput=m;
}
//+------------------------------------------------------------------+
MoveStrategy::MoveStrategy(void) {


}


MoveStrategy::~MoveStrategy(void) {


}
//+------------------------------------------------------------------+




//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void MoveStrategy::Execute(void) {
   CSafeList<GuaOrderInfo> GuaOrderInfo;
 
}
//+------------------------------------------------------------------+
