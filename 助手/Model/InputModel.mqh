//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
class InputModel
  { 
public:
   double            lots;
   int               profit;
   int               stoploss;
   InputModel(double mlots,int mprofit,int mstploss);
  };
//+------------------------------------------------------------------+

InputModel::InputModel(double mlots,int mprofit,int mstploss){

   this.lots=mlots;
   this.profit=mprofit;
   this.stoploss=mstploss;
}