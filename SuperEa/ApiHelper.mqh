//+------------------------------------------------------------------+
//|                                                          SuperEa |
//|                                  Copyright 2022, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+

#include "../Include/Jiaoyi.mqh"
#import "SuperEa.dll"
#include "./JAson.mqh"
class ApiHelper {
 public:
   int               Magic;
   jiaoyi            mJiaoyi;
   string            Execute(string method);
 private:
   void              Buy();
};
//+------------------------------------------------------------------+



//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
string ApiHelper::Execute(string txt) {
   if(txt == StringConsts::ACCOUNTBALANCE()) {
      double a = AccountInfoDouble(ACCOUNT_BALANCE);
      string res = DoubleToString(a, 2);
      return res;
   } else if(txt == StringConsts::CloseAllBuyOrder()) {
      mJiaoyi.closeallbuy(Symbol(), 0);
      return "OK";
   } else if(txt == StringConsts::CloseAllSellOrder()) {
      mJiaoyi.closeallsell(Symbol(), 0);
      return "OK";
   } else if(txt == StringConsts::CloseAllOrder()) {
      mJiaoyi.closeall(Symbol(), 0);
      return "OK";
   } else if(txt == StringConsts::Buy()) {
      string res = InteractionHelper::GetData();
   } else if(txt == StringConsts::Sell()) {
   } else if(txt == "Test") {
      return "Test";
   }
   return "";
}



//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void ApiHelper::Buy(){
    string params = InteractionHelper::GetData();
    

}
//+------------------------------------------------------------------+
