//+------------------------------------------------------------------+
//|                                                      ProjectName |
//|                                      Copyright 2020, CompanyName |
//|                                       http://www.companyname.net |
//+------------------------------------------------------------------+

//+------------------------------------------------------------------+
//同向首尾对冲模式
enum HeadToTailHedgeModel {

   LastThreeAndFirstOrders = 0,//最后三单和首单

   FirstAndLastThreeOrders = 1,//首尾对冲3单

   FirstAndLastFourOrders = 2,//首尾对冲4单

   TailNProfitHedgingFirstOrders = 3,//尾N盈利对冲首1单

   TailNProfitHedgingTwoOrders = 4,//尾N盈利对冲首2单
};
enum TrendHedgeReverse {
   /*
   如果参数 __顺势单反向对冲_启用 则顺势单反向对冲则开启
   对冲方式:

   顺势组和逆1：
   顺势组跟逆第一单对冲 是所有顺势组订单
   顺势组和逆13,
   顺势组跟逆第1 ，3单对冲
   顺势组和逆135
   顺势组跟逆势第1,3,5订单对冲
   每种对冲方式盈利点数 (扣除了手续费 扣除了库存费 )大于 __顺势组反向对冲盈利点数 则平仓
   */
   TrendHedgeReverseFirst=0,//顺势组和逆1

   TrendHedgeReverseFirstAndThird=1,//顺势组和逆13

   TrendHedgeReverseFirstAndThirdAndFifth=2//顺势组和逆135
};

enum ToWayHedgeTypes{

 ReverseProfitHedgeReverseFirstTrendLast=0, //_逆N盈对冲逆1和顺尾_
      
 ReverseProfitHedgeReverseFirstAndThirdTrendLast=1,//_逆N盈对冲逆13和顺尾_
 ReverseProfitHedgeReverseFirstAndThirdAndFifthTrendLast=2//_逆N盈对冲逆135和顺尾_
 //逆N盈对冲逆135和顺尾
};



/*
#### 1. _逆N盈对冲逆1和顺尾_  </br>
逆势单盈利单对冲逆1和顺势单最后一单  N指最少满足条件的订单数 注:有可能2 3都满足 取最小的2 </br>

#### 2. _逆N盈对冲逆13和顺尾_ </br>
逆势单盈利单对冲逆1和逆3和顺势组最后一单  N指最少满足条件的订单数 </br>

#### 3. _逆N盈对冲逆135和顺尾_</br>

*/

