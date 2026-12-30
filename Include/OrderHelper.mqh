//+------------------------------------------------------------------+
//|                                                  OrderHelper.mqh |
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



#include <Arrays/ArrayInt.mqh>
#include "../Include/Notify.mqh"
#include "./InputModel.mqh"
#include "../Include/Jiaoyi.mqh"
#include "../Include/Util.mqh"
#include "../Include/hash.mqh"
#include  "../Include/Model/PositionEntity.mqh"
#include <Arrays/List.mqh>
#include <Generic/HashMap.mqh>
#include <Arrays/ArrayString.mqh>
#include "../Include/Shuju.mqh"
#include "../Include/JAson.mqh"
#include "../Include/CSafeList.mqh"
#include "../Include/ImportDll.mqh"
#include <Trade/Trade.mqh>


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
class OrderHelper {
public:

   ShuJu             mShuju;
   Util              mUtil;
   bool              mPass;
   Notify            mNotify;
   jiaoyi            mjiaoyi;
   int               mIntArray;
   CArrayInt         mMinutesIntArray;
   InputModel        mInputModel;
   //盈利情况
   CHashMap<long, bool>mProfitDetail;
   //浮亏情况
   CHashMap<long, bool>mStopLossDetail;
   ulong             mNotifiedDeals[256];
   int               mNotifiedDealCursor;
   string            mHookUrl;
                     OrderHelper();
   bool              IsDealAlreadyNotified(ulong dealTicket);
   void              MarkDealNotified(ulong dealTicket);
   /// @brief 应用传入配置，初始化盈亏统计、分钟提醒和通知地址。
   /// @param iInputModel 包含提醒分钟列表和通知地址的输入配置。
   /// @note 分钟单位为分；通知地址为空时由通知类跳过发送，本方法不发起交易或通知。
   void              SetInputModel(InputModel& iInputModel);
   /// @brief 按 JSON 配置检查持仓来源、仓位上限和自动止损止盈。
   /// @param jsonData 包含 PositionSet 等风险参数的 JSON 配置。
   /// @note 解析失败或分组方向无法识别时跳过相应处理；点数按持仓品种 ResolveRate 四舍五入换算，可能修改或关闭持仓。
   void              CheckOrders(string jsonData);
   /// @brief 监听交易事务：仅在真实买卖成交（TRADE_TRANSACTION_DEAL_ADD）时按成交单号去重后发送一次开仓/平仓通知。
   /// @param mqltran 终端回调的交易事务结构。
   /// @note 忽略挂单/历史记录/修改止损止盈/请求确认等非成交事务，避免单次开平仓重复触发多条通知；仅在开仓/反手成交后复核当日交易次数上限。
   void              ListenOrders(const MqlTradeTransaction& mqltran);
   /// @brief 为当前已选中且缺少止盈的持仓设置配置止盈点数。
   /// @param index 待修改持仓在终端持仓列表中的索引。
   /// @note 调用者须已选中对应持仓；按持仓品种 ResolveRate 四舍五入换算点数，委托交易帮助器提交止盈修改。
   void              ListenAutoSetTp(int index);
   void              NotifyOrdersInfo();
   void              NotifyOrderProfit();
   void              NotifyStopLoss();
   /// @brief 汇总各品种浮动盈亏，并按已有账户余额比例阈值执行风险控制。
   /// @note 金额单位为账户货币；超过现有阈值时可能平仓，日志数值采用显式格式化。
   void              ExecuteOrderRiskListen();
   void              CheckPositionCount();
   void              ListenOrder();
   /// @brief 统计服务器当日交易次数，超过配置上限时执行平仓并发送提醒。
   /// @note 使用 EA 魔术号筛选成交；依赖终端历史数据，可能关闭持仓并发送外部通知。
   void              MonitorOrderNum();


   void              ListenPendOrderFrom();
};


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 统计服务器当日交易次数，超过配置上限时执行平仓并发送提醒。
/// @note 使用 EA 魔术号筛选成交；依赖终端历史数据，可能关闭持仓并发送外部通知。
void OrderHelper::MonitorOrderNum(void) {
   datetime _now= TimeLocal();
   datetime _serviceTime= TimeCurrent();
   int diffHours = (int)((_now - _serviceTime) / 3600);
   Print("相差小时数: ", diffHours);
   MqlDateTime dt;
   TimeToStruct(_now, dt);
   dt.min=0;
   dt.hour=0;
   dt.sec=0;
   datetime _start= StructToTime(dt);
   _start-=diffHours * 3600;
   int total= CountDeals(_start,_serviceTime,NULL,mInputModel.Magic);
   string message=StringFormat("今天交易了%d次", total);
   printf(message);
   PrintFormat("最多交易%d", mInputModel.MaxCount);
   if(total>mInputModel.MaxCount) {
      mjiaoyi.closeall();
      string message="你交易到最大频次,请立即停止交易";
      mNotify.Info(message);
   }

}

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
int CountDeals(datetime fromTime, datetime toTime, string symbol = NULL, long magic = -1) {
   if(!HistorySelect(fromTime, toTime))
      return 0;

   int total = HistoryDealsTotal();
   int count = 0;

   for(int i = 0; i < total; i++) {
      ulong ticket = HistoryDealGetTicket(i);
      if(ticket == 0)
         continue;

      if(symbol != NULL && symbol != "" &&
            HistoryDealGetString(ticket, DEAL_SYMBOL) != symbol)
         continue;

      if(magic != -1 &&
            HistoryDealGetInteger(ticket, DEAL_MAGIC) != magic)
         continue;

      long entry = HistoryDealGetInteger(ticket, DEAL_ENTRY);

// 只统计进场成交；如果平仓也算，就去掉这段过滤
      if(entry != DEAL_ENTRY_IN)
         continue;

      count++;
   }

   return count;
}
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void OrderHelper::ListenOrder() {

   int a= PositionsTotal();
   if(a>0) {
      //--- 获得分隔符代码
      datetime now = TimeCurrent();
      MqlDateTime datestruct1;
      TimeToStruct(now, datestruct1);
      if(datestruct1.sec == 0 && mPass) {
         mPass = false;
         if(datestruct1.min==5||
               datestruct1.min==5||
               datestruct1.min==15||
               datestruct1.min==25||
               datestruct1.min==35||
               datestruct1.min==45||

               datestruct1.min==55
           ) {
            mNotify.Info("有持仓订单,请不要看盘,最好隔天看盘");
         }
      }

   }
}


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 汇总各品种浮动盈亏，并按已有账户余额比例阈值执行风险控制。
/// @note 金额单位为账户货币；超过现有阈值时可能平仓，日志数值采用显式格式化。
void OrderHelper::ExecuteOrderRiskListen(void) {

   double _money= MathMax(AccountInfoDouble(ACCOUNT_BALANCE),100);
   double eq=AccountInfoDouble(ACCOUNT_EQUITY);


// Calculate the drawdown threshold
// Check if floating loss exceeds the threshold
//
//   if (floatingLoss<0&& MathAbs(floatingLoss/_money)>0.15) {
//      mjiaoyi.closeall();
//   }
   int positionTotal = PositionsTotal();
   CHashMap<string,double> _ProfitCache=new CHashMap<string,double>();
   for(int i = positionTotal - 1; i >= 0; i--) {
      if(PositionGetTicket(i) > 0) {
         long id = PositionGetInteger(POSITION_IDENTIFIER);
         double profit = PositionGetDouble(POSITION_PROFIT);
         string msymbol = PositionGetString(POSITION_SYMBOL);
         if(_ProfitCache.ContainsKey(msymbol)) {
            double _p=0;
            _ProfitCache.TryGetValue(msymbol,_p);
            double _sum= _p+profit;
            _ProfitCache.TrySetValue(msymbol,_sum);
         } else {
            _ProfitCache.TrySetValue(msymbol,profit);
         }
      }
   }
   string _keys[];
   double _values[];
   _ProfitCache.CopyTo(_keys,_values,0);
   for(int i=0;i<ArraySize(_keys);i++) {
      string _item_symbol=   _keys[i];
      double _symbol_profit=0;
      _ProfitCache.TryGetValue(_item_symbol,_symbol_profit);
      if(_symbol_profit<0&& MathAbs(_symbol_profit/_money)>0.17) {
         PrintFormat("%s的浮亏%.8f", _item_symbol, _symbol_profit);
         mjiaoyi.closeall(_item_symbol,0);
      }
   }

}







//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void OrderHelper::NotifyStopLoss() {
   int positionTotal = PositionsTotal();
   CHashMap<string, double> mDetails;
   for(int i = positionTotal - 1; i >= 0; i--) {
      if(PositionGetTicket(i) > 0) {
         long id = PositionGetInteger(POSITION_IDENTIFIER);
         double profit = PositionGetDouble(POSITION_PROFIT);
         double volumn = PositionGetDouble(POSITION_VOLUME);
         double points = profit / volumn;
         string msymbol = PositionGetString(POSITION_SYMBOL);
         ENUM_POSITION_TYPE positiontype = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
         string key = msymbol + ":" + EnumToString(positiontype);
         if(mDetails.ContainsKey(key)) {
            double sum;
            mDetails.TryGetValue(key, sum);
            sum += profit;
            mDetails.TrySetValue(key, sum);

         } else {
            mDetails.Add(key, profit);
         }
      }
   }

}



//+------------------------------------------------------------------+
//|   浮亏超过800点提醒                                                       |
//+------------------------------------------------------------------+
void OrderHelper::NotifyOrderProfit() {
   if(mInputModel.IsNotifyProfitAndLoss) {
      int positionTotal = PositionsTotal();
      int t = PositionsTotal();
      for(int i = t - 1; i >= 0; i--) {
         if(PositionGetTicket(i) > 0) {
            long id = PositionGetInteger(POSITION_IDENTIFIER);
            double profit = PositionGetDouble(POSITION_PROFIT);
            double volumn = PositionGetDouble(POSITION_VOLUME);
            double points = profit / volumn;
            string msymbol = PositionGetString(POSITION_SYMBOL);

            //检查订单盈利情况
            if(points > 0) {

               bool exists = mProfitDetail.ContainsKey(id);
               if(points > mInputModel.profitPoints) {
                  if(!exists) {

                     mNotify.Info("订单Id:" + IntegerToString(id) + "    品种:" + msymbol + "盈利超过" + IntegerToString(mInputModel.profitPoints) + "点 ");
                     mProfitDetail.Add(id, true);
                     if(mProfitDetail.ContainsKey(id)) {
                        printf("");
                     }
                  }
               }
            } else if(points < 0) {

               bool existLoss = mStopLossDetail.ContainsKey(id);
               double absPoints = MathAbs(points);
               bool res = absPoints > mInputModel.stoplossPoints;
               if(res) {
                  if(!existLoss) {

                     mNotify.Info("订单Id:" + IntegerToString(id) + "    品种:" + msymbol + "浮亏超过" + IntegerToString(mInputModel.stoplossPoints) + "点 ");
                     mStopLossDetail.Add(id, true);

                     if(mStopLossDetail.ContainsKey(id)) {
                        printf("");
                     }
                  }
               }
            }

         }
      }
   }
}


//+------------------------------------------------------------------+
//|    构造与成交去重缓存                                            |
//+------------------------------------------------------------------+
OrderHelper::OrderHelper() {
   mPass = true;
   mNotifiedDealCursor = 0;
   ArrayInitialize(mNotifiedDeals, 0);
}

bool OrderHelper::IsDealAlreadyNotified(ulong dealTicket) {
   if(dealTicket == 0)
      return false;
   int size = ArraySize(mNotifiedDeals);
   for(int i = 0; i < size; i++) {
      if(mNotifiedDeals[i] == dealTicket)
         return true;
   }
   return false;
}

void OrderHelper::MarkDealNotified(ulong dealTicket) {
   if(dealTicket == 0)
      return;
   int size = ArraySize(mNotifiedDeals);
   if(size <= 0)
      return;
   mNotifiedDeals[mNotifiedDealCursor % size] = dealTicket;
   mNotifiedDealCursor = (mNotifiedDealCursor + 1) % size;
}

//+------------------------------------------------------------------+
//|    监听订单情况                                                              |
//+------------------------------------------------------------------+
/// @brief 仅在新增真实买卖成交时按 deal 票号去重后发送一次开仓或平仓通知。
void OrderHelper::ListenOrders(const MqlTradeTransaction &mqltran) {
   if(mqltran.type != TRADE_TRANSACTION_DEAL_ADD)
      return;
   if(mqltran.deal == 0)
      return;
   if(IsDealAlreadyNotified(mqltran.deal))
      return;

   bool dealSelected = HistoryDealSelect(mqltran.deal);
   if(!dealSelected) {
      datetime now = TimeCurrent();
      if(HistorySelect(now - 86400, now + 86400))
         dealSelected = HistoryDealSelect(mqltran.deal);
   }

   ENUM_DEAL_TYPE dealType = dealSelected
      ? (ENUM_DEAL_TYPE)HistoryDealGetInteger(mqltran.deal, DEAL_TYPE)
      : mqltran.deal_type;
   if(dealType != DEAL_TYPE_BUY && dealType != DEAL_TYPE_SELL)
      return;

   ENUM_DEAL_ENTRY dealEntry = dealSelected
      ? (ENUM_DEAL_ENTRY)HistoryDealGetInteger(mqltran.deal, DEAL_ENTRY)
      : DEAL_ENTRY_IN;
   if(dealSelected &&
      dealEntry != DEAL_ENTRY_IN &&
      dealEntry != DEAL_ENTRY_OUT &&
      dealEntry != DEAL_ENTRY_OUT_BY &&
      dealEntry != DEAL_ENTRY_INOUT)
      return;

   MarkDealNotified(mqltran.deal);

   string dealSymbol = dealSelected ? HistoryDealGetString(mqltran.deal, DEAL_SYMBOL) : mqltran.symbol;
   double dealVolume = dealSelected ? HistoryDealGetDouble(mqltran.deal, DEAL_VOLUME) : mqltran.volume;
   double dealPrice  = dealSelected ? HistoryDealGetDouble(mqltran.deal, DEAL_PRICE)  : mqltran.price;
   double dealProfit = dealSelected ? HistoryDealGetDouble(mqltran.deal, DEAL_PROFIT) : 0.0;
   int digits = (int)SymbolInfoInteger(dealSymbol, SYMBOL_DIGITS);
   if(digits <= 0 || digits > 8)
      digits = 5;

   string header = "";
   if(!dealSelected) {
      string dirText = (dealType == DEAL_TYPE_BUY) ? "买入" : "卖出";
      header = StringFormat("有订单成交, 品种:%s 方向:%s 手数:%.2f 成交价:%s",
                            dealSymbol, dirText, dealVolume, DoubleToString(dealPrice, digits));
   } else if(dealEntry == DEAL_ENTRY_IN) {
      string dirText = (dealType == DEAL_TYPE_BUY) ? "多单" : "空单";
      header = StringFormat("有新订单开仓, 品种:%s 方向:%s 手数:%.2f 成交价:%s",
                            dealSymbol, dirText, dealVolume, DoubleToString(dealPrice, digits));
   } else if(dealEntry == DEAL_ENTRY_OUT || dealEntry == DEAL_ENTRY_OUT_BY) {
      string dirText = (dealType == DEAL_TYPE_SELL) ? "平多" : "平空";
      header = StringFormat("有订单被平掉, 品种:%s 方向:%s 手数:%.2f 成交价:%s 盈亏:%.2f",
                            dealSymbol, dirText, dealVolume, DoubleToString(dealPrice, digits), dealProfit);
   } else {
      string dirText = (dealType == DEAL_TYPE_BUY) ? "反手做多" : "反手做空";
      header = StringFormat("有订单反手成交, 品种:%s 方向:%s 手数:%.2f 成交价:%s 盈亏:%.2f",
                            dealSymbol, dirText, dealVolume, DoubleToString(dealPrice, digits), dealProfit);
   }

   string message = header + "\r\n当前余额： " + DoubleToString(AccountInfoDouble(ACCOUNT_BALANCE), 2) + "\r\n";
   int t = PositionsTotal();
   for(int i = t - 1; i >= 0; i--) {
      if(PositionGetTicket(i) > 0) {
         string orderSymbol = PositionGetSymbol(i);
         double lot = PositionGetDouble(POSITION_VOLUME);
         double currentProfit = PositionGetDouble(POSITION_PROFIT);
         message += "当前品种:" + orderSymbol + "  " + " 手数:" + DoubleToString(lot, 2) + " 利润:" + DoubleToString(currentProfit, 2) + "\r\n";
      }
   }
   mNotify.Info(message);
   if(!dealSelected || dealEntry == DEAL_ENTRY_IN || dealEntry == DEAL_ENTRY_INOUT)
      MonitorOrderNum();
}

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 按 JSON 配置检查持仓来源、仓位上限和自动止损止盈。
/// @param jsonData 包含 PositionSet 等风险参数的 JSON 配置。
/// @note 解析失败或分组方向无法识别时跳过相应处理；自动补止损与自动补止盈分别受 IsAutoAddSl、IsAutoSetTp 独立控制，按持仓品种 ResolveRate 四舍五入换算点数，可能修改或关闭持仓。
void OrderHelper::CheckOrders(string jsonData) {
//检查是否重仓
//检查订单是否来自ea机器人
//
//如果启用自动增加止损
   CJAVal js(NULL, jtUNDEF);
   js.Clear();
   bool deserializeSuccess = js.Deserialize(jsonData);
   if(!deserializeSuccess) {
      return;
   }
   bool IsFixedPosition = js["PositionSet"].getBool("IsFixedPosition");
   bool IsPercentage = js["PositionSet"].getBool("IsPercentage");
   double account = AccountInfoDouble(ACCOUNT_BALANCE);
// double maxLotSum = mUtil.GetLot(mInputModel.maxPositionSumPercent, account);
   int t = PositionsTotal();
   PositionEntity mPositions[  ];
   ArrayResize(mPositions, t);
   CHashMap<string, double> mHashMap;
   CArrayString mKeys;

   string currentSymbol = Symbol();
   CHashMap<long, datetime> DateCachce;
   CHashMap<long, string>SymbolCache;
   CHashMap<string, long> SymbolDateCache; //类型最小时间Id
   CHashMap<long, double>TpCache;
   CHashMap<long, double>SlCache;
   for(int i = t - 1; i >= 0; i--) {
      if(PositionGetTicket(i) > 0) {
         PositionEntity *mPosition = new PositionEntity;
         mPosition.Index = i;
         mPosition.Magic = PositionGetInteger(POSITION_MAGIC) ;
         mPosition.Sl = PositionGetDouble(POSITION_SL);
         mPosition.TP = PositionGetDouble(POSITION_TP);
         mPosition.SymbolStr = PositionGetString(POSITION_SYMBOL);
         mPosition.Volume = PositionGetDouble(POSITION_VOLUME);
         mPosition.PostionType = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
         mPosition.Time = (datetime)PositionGetInteger(POSITION_TIME);
         mPosition.Identifier = PositionGetInteger(POSITION_IDENTIFIER);
         mPosition.CommentStr = PositionGetString(POSITION_COMMENT);
         DateCachce.TrySetValue(mPosition.Identifier, mPosition.Time);
         TpCache.TrySetValue(mPosition.Identifier, mPosition.TP);
         SlCache.TrySetValue(mPosition.Identifier, mPosition.Sl);
         string mSymbol =     mPosition.SymbolStr;
         string key = "";
         if(mPosition.PostionType == POSITION_TYPE_BUY) {
            key = mSymbol + "|" + "Buy";
         } else {
            key = mSymbol + "|" + "Sell";
         }
         if(!SymbolCache.ContainsKey(mPosition.Identifier)) {
            SymbolCache.TrySetValue(mPosition.Identifier, key);
         }
         if(!SymbolDateCache.ContainsKey(key)) {
            SymbolDateCache.TrySetValue(key, mPosition.Identifier);
         } else {
            //比较是不是最小
            long tmpId;
            SymbolDateCache.TryGetValue(key, tmpId);
            datetime _time;
            DateCachce.TryGetValue(tmpId, _time);
            if(mPosition.Time <= _time) {
               SymbolDateCache.TrySetValue(key, mPosition.Identifier);
            }
         }
         //暂时只处理ea关联的品种的订单
         //是否自动设置止损
         //检查订单是否重仓
         if(mInputModel.IsCheckOrder) {
            double lot = mPosition.Volume;
            double caculateLot = mUtil.GetLot(10, account);
            if(caculateLot < 0.01) {
               caculateLot = 0.01;
            }
            if(lot > caculateLot) {
               //TODO改为减仓
               //mjiaoyi.closeOrder(i);
               double passLot = mUtil.GetLot(10, account);

               double shouldReduceLot = lot - passLot;
               //开始减仓
               printf("开始减仓0");
               mjiaoyi.reduceWarehouse(i, shouldReduceLot);
               mPosition.Volume = passLot;
            }
         }
         ////是否限制最大仓位之和
         if(mInputModel.isLimitPositionSum) {


            bool exists =  mHashMap.ContainsKey(key);
            int keyIndex = mKeys.Search(key);
            if(keyIndex == -1) {
               mKeys.Add(key);
               mKeys.Sort();
            }
            if(exists) {
               double existsLot ;
               mHashMap.TryGetValue(key, existsLot);
               double sum =  existsLot +  mPosition.Volume;
               mHashMap.TrySetValue(key, sum);
               //暂时直接平仓
            } else {
               mHashMap.Add(key,  mPosition.Volume);
            }
         }
         //检查订单是否来自ea
         if(mInputModel.IsCheckOrderSource) {
            long magic = mPosition.Magic;
            if(magic != mInputModel.Magic) {
               printf("不来自手工单平仓");
               mjiaoyi.closeOrder(i);
            }
         }

         mPositions[i] = (mPosition);
      }
   }

   if(mInputModel.IsAutoAddSl || mInputModel.IsAutoSetTp) {



      string Keys[];
      long _minOrders[];
      SymbolDateCache.CopyTo(Keys, _minOrders, 0);
      if(_minOrders.Size() > 0) {
         for(int i = 0; i < ArraySize(_minOrders); i++) {
            long _orderId = _minOrders[i];
            if(PositionSelectByTicket(_orderId)) {
               double sl = PositionGetDouble(POSITION_SL);
               double tp = PositionGetDouble(POSITION_TP);
               string mSymbol = PositionGetString(POSITION_SYMBOL);
               long index =   PositionGetInteger(POSITION_TICKET);
               double _priceOpen=PositionGetDouble(POSITION_PRICE_OPEN);
               ENUM_POSITION_TYPE   _positionType   = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);

               double symbolRate = mInputModel.ResolveRate(mSymbol);
               if(mInputModel.IsAutoSetTp && tp == 0) {
                  long tpPoints = (long)MathRound((double)mInputModel.AutoTpPoint * symbolRate);
                  if(tpPoints > 0) {
                     mjiaoyi.modifysltppointbyid(_orderId, 0, tpPoints);
                     PositionSelectByTicket(_orderId);
                     tp = PositionGetDouble(POSITION_TP);
                  }
                  TpCache.TrySetValue(_orderId, tp);
               } else {
                  TpCache.TrySetValue(_orderId, tp);
               }
               if(mInputModel.IsAutoAddSl && sl == 0) {
                  long slPoints = (long)MathRound((double)mInputModel.AutoSlPoint * symbolRate);
                  if(slPoints > 0) {
                     mjiaoyi.modifysltppointbyid(_orderId, slPoints, 0);
                     PositionSelectByTicket(_orderId);
                     sl = PositionGetDouble(POSITION_SL);
                  }
                  SlCache.TrySetValue(_orderId, sl);
               } else {
                  SlCache.TrySetValue(_orderId, sl);
               }


               //##############################################################################################################################################################################################



               //开始检测
               int  _positionTotal=PositionsTotal();
               for(int i=0;i<_positionTotal;i++) {
                  if(PositionGetTicket(i)) {
                     long _item_id=PositionGetInteger(POSITION_IDENTIFIER);
                     if(_item_id==_orderId) {
                        continue;
                     }
                     string _sym= PositionGetString(POSITION_SYMBOL);
                     double _point= SymbolInfoDouble(_sym,SYMBOL_POINT);
                     double _otherRate = mInputModel.ResolveRate(mSymbol);
                     if(_point <= 0.0 || _otherRate <= 0.0) {
                        continue;
                     }
                     double _itemopenPrice=   PositionGetDouble(POSITION_PRICE_OPEN);

                     ENUM_POSITION_TYPE _item_type=(ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
                     if(_item_type==_positionType) {

                        switch(_positionType) {
                        case   POSITION_TYPE_BUY :
                           //
                        {
                           double distance = ((_itemopenPrice-_priceOpen)/_point/_otherRate);
                           if(MathAbs(distance)<mInputModel.Distance) {
                              PrintFormat("距离是%.8f", distance);
                              mjiaoyi.closeOrder(i);
                           }
                        }
                        break;
                        case POSITION_TYPE_SELL: {

                           double distance = ((_itemopenPrice-_priceOpen)/_point/_otherRate);
                           if(MathAbs(distance)<mInputModel.Distance) {
                              PrintFormat("距离是%.8f", distance);
                              mjiaoyi.closeOrder(i);
                           }
                        }

                        break;
                        }
                     }
                  }
               }


               //##############################################################################################################################################################################################



            }
         }
      }
      for(int i = t - 1; i >= 0; i--) {
         if(PositionGetTicket(i) > 0) {
            string key = "";
            string mSymbol = PositionGetString(POSITION_SYMBOL);
            ENUM_POSITION_TYPE  PostionType = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
            if(PostionType == POSITION_TYPE_BUY) {
               key = mSymbol + "|" + "Buy";
            } else {
               key = mSymbol + "|" + "Sell";
            }
            double sl = PositionGetDouble(POSITION_SL);
            double tp = PositionGetDouble(POSITION_TP);
            if((mInputModel.IsAutoAddSl && sl == 0) || (mInputModel.IsAutoSetTp && tp == 0)) {
               if(SymbolDateCache.ContainsKey(key)) {
                  long _earlierOrder;

                  SymbolDateCache.TryGetValue(key, _earlierOrder);
                  if(mInputModel.IsAutoAddSl && sl == 0) {
                     double _minSl = 0.0;
                     if(SlCache.TryGetValue(_earlierOrder, _minSl) && _minSl > 0.0) {
                        mjiaoyi.modifysltpByPrice(i, _minSl, 0);
                     }
                  }
                  if(mInputModel.IsAutoSetTp && tp == 0) {
                     double _minTp = 0.0;
                     if(TpCache.TryGetValue(_earlierOrder, _minTp) && _minTp > 0.0) {
                        mjiaoyi.modifysltpByPrice(i, 0, _minTp);
                     }
                  }
               }

            }

         }
      }
   }

   double maxLot = mUtil.GetLot(mInputModel.PositionSum, account);
//如果限制总仓位之和
   if(mInputModel.isLimitPositionSum) {
      int count = mKeys.Total();
      for(int i = 0; i < count; i++) {
         string key = mKeys[i];
         double mSumLot;
         mHashMap.TryGetValue(key, mSumLot);
         if(mSumLot > maxLot) {
            //如果大于了 则减仓
            string sep = "|";              // 分隔符为字符分隔
            ushort u_sep;
            u_sep = StringGetCharacter(sep, 0);
            string result[];
            if(key.Split(u_sep, result) != 2) {
               continue;
            }
            uint size =   mPositions.Size();
            string symbol = result[0];
            ENUM_POSITION_TYPE positionType;
            if(result[1] == "Buy") {
               positionType = POSITION_TYPE_BUY;
            } else if(result[1] == "Sell") {
               positionType = POSITION_TYPE_SELL;
            } else {
               continue;
            }
            PositionEntity orders[];
            ArrayResize(orders, size);
            int mOrdersSize = 0;
            for(uint index = 0; index < size; index++) {
               PositionEntity d =   mPositions[index];
               if(d.PostionType == positionType && d.SymbolStr == symbol) {
                  orders[mOrdersSize] = d;
                  mOrdersSize++;
               }
            }
            ArrayResize(orders, mOrdersSize);
            //开始按照开盘时间进行倒叙排序
            uint total = orders.Size();
            mUtil.Qsort(orders, 0, mOrdersSize - 1);
            double needSub = mSumLot - maxLot;
            int mIndex = mOrdersSize;
            while(needSub > 0 && needSub > 0 && mIndex > 0) {
               PositionEntity p = orders[mIndex - 1];
               if(CompareDoubles(needSub, p.Volume)) {
                  mjiaoyi.closeOrder(p.Index);
                  needSub -= p.Volume;
               } else {
                  mjiaoyi.reduceWarehouse(p.Index, p.Volume - needSub);
                  needSub = 0;
               }
            }
         }
      }
   }
}


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
bool CompareDoubles(double number1, double number2) {
   if(NormalizeDouble(number1 - number2, 8) >= 0)
      return(true);
   else
      return(false);
}
//+------------------------------------------------------------------+
//|通知订单                                                                  |
//+------------------------------------------------------------------+
void OrderHelper::NotifyOrdersInfo(void) {
   if(mInputModel.IsCheckPrice) {
      //--- 获得分隔符代码
      datetime now = TimeCurrent();
      MqlDateTime datestruct1;
      TimeToStruct(now, datestruct1);
      if(datestruct1.sec == 0 && mPass) {
         mPass = false;
         int index =  mMinutesIntArray.Search(datestruct1.min);
         if(index != -1) {
            //元素被发现
            string msysbol = Symbol();
            string message = "";
            message += "当前品种: " + msysbol + "\r\n";
            double ask = SymbolInfoDouble(Symbol(), SYMBOL_ASK);
            double bid = SymbolInfoDouble(Symbol(), SYMBOL_BID);
            message += "当前Ask价格 : " + DoubleToString(ask) + "\r\n";
            message += "当前Bid价格 :" + DoubleToString(bid) + "\r\n";
            double profit = AccountInfoDouble(ACCOUNT_PROFIT);
            double balance = AccountInfoDouble(ACCOUNT_BALANCE);
            message += "当前浮盈 " + DoubleToString(profit) + "\r\n";
            message += "当前余额 " + DoubleToString(balance) + "\r\n";
            //开始遍历所有订单
            message += "所有订单:  \r\n";
            int positionTotal = PositionsTotal();
            int t = PositionsTotal();
            for(int i = t - 1; i >= 0; i--) {
               if(PositionGetTicket(i) > 0) {
                  string orderSymbol = PositionGetSymbol(i);
                  double lot = PositionGetDouble(POSITION_VOLUME) ;
                  double currentProfit = PositionGetDouble(POSITION_PROFIT);
                  message += "当前品种:" + orderSymbol + "  " + " 手数:" + DoubleToString(lot) + " 利润:" + DoubleToString(currentProfit) + "\r\n";
               }
            }
            message += mInputModel.Remind;
#ifdef _RELEASE

            mNotify.Info(message);
#endif

         }
      } else {
         mPass = true;
      }
   }
   NotifyOrderProfit();
}







//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 应用传入配置，初始化盈亏统计、分钟提醒和通知地址。
/// @param iInputModel 包含提醒分钟列表和通知地址的输入配置。
/// @note 分钟单位为分；通知地址为空时由通知类跳过发送，本方法不发起交易或通知。
void OrderHelper::SetInputModel(InputModel & iInputModel) {
   mProfitDetail = new CHashMap<long, bool>;
   mStopLossDetail = new CHashMap<long, bool>;
   mInputModel = iInputModel;
   string str = ",";
   ushort u_sep = StringGetCharacter(str, 0);
   string  result[];
   StringSplit(mInputModel.Minutes, u_sep, result);
   for(long i = 0; i < result.Size(); i++) {
      string r = result[i];
      int re = (int)StringToInteger(r);
      mMinutesIntArray.Add(re);
   }
   mMinutesIntArray.Sort();
   mHookUrl = mInputModel.hookUrl;
   mNotify.setHookUrl(mHookUrl);
   mNotify.setWxPushUrl(mInputModel.WxPushUrl);

   mPass = true;
}
//+------------------------------------------------------------------+
//|            监听是否设置止盈                                                      |
//+------------------------------------------------------------------+
/// @brief 为当前已选中且缺少止盈的持仓设置配置止盈点数。
/// @param index 待修改持仓在终端持仓列表中的索引。
/// @note 调用者须已选中对应持仓；按持仓品种 ResolveRate 四舍五入换算点数，委托交易帮助器提交止盈修改。
void OrderHelper::ListenAutoSetTp(int index) {
   double tpoint = PositionGetDouble(POSITION_TP);
   if(tpoint == NULL || tpoint == 0) {
      //修改止盈
      string posSymbol = PositionGetString(POSITION_SYMBOL);
      double symbolRate = mInputModel.ResolveRate(posSymbol);
      long autoTpPoint = (long)MathRound((double)mInputModel.AutoTpPoint * symbolRate);
      if(autoTpPoint > 0) {
         printf("修改止盈止损");
         mjiaoyi.modifysltp(index, 0, autoTpPoint);
      }
   }
}
//+------------------------------------------------------------------+
//+------------------------------------------------------------------+

//+------------------------------------------------------------------+

//+------------------------------------------------------------------+



//+------------------------------------------------------------------+

//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
//|  ListenPendOrderFrom - delete pending orders not from our magic  |
//+------------------------------------------------------------------+
void OrderHelper::ListenPendOrderFrom(void) {
   CTrade trade;
   int total = OrdersTotal();
   for(int i = total - 1; i >= 0; i--) {
      ulong ticket = OrderGetTicket(i);
      if(ticket > 0) {
         long magic = OrderGetInteger(ORDER_MAGIC);
         if(magic != mInputModel.Magic) {
            string symbol = OrderGetString(ORDER_SYMBOL);
            printf("delete pending order ticket: " + IntegerToString(ticket) + " symbol: " + symbol + " magic: " + IntegerToString(magic));
            trade.OrderDelete(ticket);
         }
      }
   }
}
//+------------------------------------------------------------------+
