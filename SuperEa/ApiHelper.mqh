//+------------------------------------------------------------------+
//|                                                          SuperEa |
//|                                  Copyright 2022, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+


#include "../Include/Util.mqh"
#include "../Include/Shuju.mqh"
#include "../Include/Hua.mqh"
#include "../Include/ImportDll.mqh"
#include "../Include/IndicatorData.mqh"
#include "../Include/IndicatorInput.mqh"
#include "../Include/JAson.mqh"
#include "../Include/CCandlePattern.mqh"
#include "../Include/jiaoyi.mqh"
#include "../Include/InputModel.mqh"
#include "../Include/Model/GuaModel.mqh"
#include "./BtnEnum.mqh"
#include <Arrays\ArrayInt.mqh>
class ApiHelper {
private:
   huaduixiang       mhua;
   jiaoyi            mJiaoyi;
   InputModel        mInputModel;
   Util              mUtil;
   int               mMagic;
   ShuJu             mShuju;
   int               Tp ;
   Notify            mNotify;
   CArrayInt         CanOpenOrderTimes;//可以开仓的分钟数集合
   /// @brief 受控读取指定周期的均线缓冲区，并确保临时指标句柄成对释放。
   /// @param values 输出时间序列数组，索引 0 为当前 K 线、索引 1 为最近已收盘 K 线。
   /// @param count 请求的 K 线根数。
   /// @param symbol 交易品种。
   /// @param timeframe 指标周期。
   /// @param maPeriod 均线计算周期，单位为 K 线根数。
   /// @return 句柄有效、历史充足且缓冲区完整复制时返回 true，否则清空输出数组并返回 false。
   bool              TryCopyMa(double &values[], int count, string symbol, ENUM_TIMEFRAMES timeframe, int maPeriod);
   /// @brief 受控读取指定周期的 MACD 主线和信号线，并确保临时指标句柄成对释放。
   /// @param mainValues 输出主线时间序列数组，对应缓冲区 0。
   /// @param signalValues 输出信号线时间序列数组，对应缓冲区 1。
   /// @param count 请求的 K 线根数。
   /// @param symbol 交易品种。
   /// @param timeframe 指标周期。
   /// @return 句柄有效、历史充足且两个缓冲区完整复制时返回 true，否则清空输出数组并返回 false。
   bool              TryCopyMacd(double &mainValues[], double &signalValues[], int count, string symbol, ENUM_TIMEFRAMES timeframe);
public:
   void              setInputModel(InputModel& obj);

   /// @brief 执行外部 API 请求并分发到对应交易或查询逻辑。
   /// @param method API 路径和查询参数文本。
   string            Execute(string method);
   ApiHelper(int magic);
   /// @brief 汇总指定品种的全部行情分析指标并序列化为 JSON。
   /// @param symbol 要分析的交易品种。
   /// @return 包含 M30、H1、H4、D1 指标快照的 JSON 数组。
   string            Indicator(string symbol);
   /// @brief 统计指定品种四个周期的最近已收盘 RSI 值及多空方向。
   /// @param symbol 要分析的交易品种。
   /// @return RSI 大于 50 为多、小于 50 为空、等于 50 为中性的指标数据。
   IndicatorData     getRsi(string symbol);
   IndicatorInput    mIndicatorInput;
   /// @brief 更新行情分析所使用的 RSI、MACD 和均线参数。
   /// @param m EA 输入参数生成的指标配置。
   void              setIndicatorInput(IndicatorInput &m);
   /// @brief 将指标数据数组序列化为行情分析接口使用的 JSON。
   /// @param datas 要序列化的指标数据数组。
   /// @return JSON 数组文本，其中未知方向序列化为 null。
   string            convertToJson(IndicatorData& datas[]);
   /// @brief 统计指定品种四个周期最近已收盘 MACD 主线相对零轴的位置。
   /// @param symbol 要分析的交易品种。
   /// @return 零轴上方为多、下方为空、等于零为中性的指标数据。
   IndicatorData     getMacdZero(string symbol);
   /// @brief 统计指定品种四个周期最近已收盘 MACD 主线与信号线的多空关系。
   /// @param symbol 要分析的交易品种。
   /// @return 主线高于信号线为多、低于信号线为空、重合或数据不可用为中性的指标数据。
   IndicatorData     getMacdCross(string symbol);
   /// @brief 统计指定品种四个周期最近已收盘快慢均线的多空关系。
   /// @param symbol 要分析的交易品种。
   /// @return 短均线高于长均线为多、低于长均线为空、重合或数据不可用为中性的指标数据。
   IndicatorData     getMaCross(string symbol);
   /// @brief 统计指定品种四个周期的短、中、长期均线排列方向。
   /// @param symbol 要分析的交易品种。
   /// @return 多头排列、空头排列或排列不明的指标数据。
   IndicatorData     getMaArrage(string symbol);
   /// @brief 识别指定品种四个周期的 K 线形态及其多空方向。
   /// @param symbol 要分析的交易品种。
   /// @return M30、H1、H4、D1 的形态识别结果。
   IndicatorData     getCandlePattern(string symbol);
   CCandlePattern    mCCandlePattern;
   void              BuyGua(GuaModelEntity &);
   void              SellGua(GuaModelEntity&);

   string            jsonbool(string t);



   void              SetInputModel(InputModel& obj);

   void              ExecuteEventQueue();
   void              UpRealBreakBuyEvent(string msymbol, double mpoint, string data, JSONObject *jo);
   void              DownRealBreakSellEvent(string msymbol, double mpoint, string data, JSONObject *jo);
   void              UpVirtualBreakSellEvent(string msymbol, double mpoint, string data, JSONObject *jo);
   void              DownVirtualBreakBuyEvent(string msymbol, double mpoint, string data, JSONObject *jo);

   void              TestInfo();
   void              UpRealBreakTrendLineEvent(string msymbol, double mpoint, string data, JSONObject *jo);
   void              DownRealBreakTrendLineEvent(string msymbol, double mpoint, string data, JSONObject *jo);
   void              UpVirtualTrendLineBreakEvent(string symbol, double mpoint, string data, JSONObject *jo);
   void              DownVirtualTrendLineBreakEvent(string symbol, double point, string data, JSONObject *jo);
   void              CloseAllOrders();
   void              CloseAllBuyOrders();
   void              CloseAllSellOrders();

   /*
    * mSymbol: 交易品种，传空字符串时使用当前图表品种。
    * Lot: 下单手数。
    * Sl: 原始止损位价格。
    * driftPoint: 漂移点数，多单时止损位向下移动。
    * stopLossPoint: 目标止损点数，用于判断市价开多或计算挂多价。
    * tpPoint: 止盈点数，0 表示不设置止盈。
    */
   string            BuyWithDriftStopLoss(string mSymbol, double Lot, double Sl, double driftPoint, double stopLossPoint, double tpPoint);

   /*
    * mSymbol: 交易品种，传空字符串时使用当前图表品种。
    * Lot: 下单手数。
    * Sl: 原始止损位价格。
    * driftPoint: 漂移点数，空单时止损位向上移动。
    * stopLossPoint: 目标止损点数，用于判断市价开空或计算挂空价。
    * tpPoint: 止盈点数，0 表示不设置止盈。
    */
   string            SellWithDriftStopLoss(string mSymbol, double Lot, double Sl, double driftPoint, double stopLossPoint, double tpPoint);


private:
   void              Buy();
   void              Sell();
};


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void ApiHelper::TestInfo(void) {
   mNotify.Info("test");

}


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void ApiHelper::setInputModel(InputModel &obj) {
   mInputModel = obj;
   mNotify.setHookUrl(obj.hookUrl);
   mUtil.ParseInt(obj.CanOpenOrderMinutes, ",",CanOpenOrderTimes);
}
//+------------------------------------------------------------------+
//|                                                                  |
//+-----------------------------------------------------------------+
/// @brief 统计指定品种四个周期的短、中、长期均线排列方向。
/// @param symbol 要分析的交易品种。
/// @return 多头排列、空头排列或排列不明的指标数据。
IndicatorData ApiHelper::getMaArrage(string symbol) {
   double shortDatas[];
   double longDatas[];
   double middleDatas[];
   IndicatorData  mData;
   mData.Label = "均线排列";
   mShuju.MA(shortDatas, 2, symbol, PERIOD_M30, mIndicatorInput.ShortMaArrage, mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice);
   mShuju.MA(longDatas, 2, symbol, PERIOD_M30, mIndicatorInput.LongMaArrage, mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice);
   mShuju.MA(middleDatas, 2, symbol, PERIOD_M30, mIndicatorInput.MiddleMaArrage, mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice);
   if(shortDatas[1] > middleDatas[1] && middleDatas[1] > longDatas[1]) {
      mData.ThirtyMinuteValue = "均线多头排列";
      mData.Bulls[0] = "true";
   } else if(shortDatas[1] < middleDatas[1] && middleDatas[1] < longDatas[1]) {
      mData.ThirtyMinuteValue = "均线空头排列";
      mData.Bulls[0] = "false";
   } else {
      mData.ThirtyMinuteValue = "均线排列不明";
      mData.Bulls[0] = "NULL";
   }
   mShuju.MA(shortDatas, 2, symbol, PERIOD_H1, mIndicatorInput.ShortMaArrage, mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice);
   mShuju.MA(longDatas, 2, symbol, PERIOD_H1, mIndicatorInput.LongMaArrage, mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice);
   mShuju.MA(middleDatas, 2, symbol, PERIOD_H1, mIndicatorInput.MiddleMaArrage, mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice);
   if(shortDatas[1] > middleDatas[1] && middleDatas[1] > longDatas[1]) {
      mData.HourValue = "均线多头排列";
      mData.Bulls[1] = "true";
   } else if(shortDatas[1] < middleDatas[1] && middleDatas[1] < longDatas[1]) {
      mData.HourValue = "均线空头排列";
      mData.Bulls[1] = "false";
   } else {
      mData.HourValue = "均线排列不明";
      mData.Bulls[1] = "NULL";
   }
   mShuju.MA(shortDatas, 2, symbol, PERIOD_H4, mIndicatorInput.ShortMaArrage, mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice);
   mShuju.MA(longDatas, 2, symbol, PERIOD_H4, mIndicatorInput.LongMaArrage, mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice);
   mShuju.MA(middleDatas, 2, symbol, PERIOD_H4, mIndicatorInput.MiddleMaArrage, mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice);
   if(shortDatas[1] > middleDatas[1] && middleDatas[1] > longDatas[1]) {
      mData.FourHourValue = "均线多头排列";
      mData.Bulls[2] = "true";
   } else if(shortDatas[1] < middleDatas[1] && middleDatas[1] < longDatas[1]) {
      mData.FourHourValue = "均线空头排列";
      mData.Bulls[2] = "false";
   } else {
      mData.FourHourValue = "均线排列不明";
      mData.Bulls[2] = "NULL";
   }
   mShuju.MA(shortDatas, 2, symbol, PERIOD_D1, mIndicatorInput.ShortMaArrage, mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice);
   mShuju.MA(longDatas, 2, symbol, PERIOD_D1, mIndicatorInput.LongMaArrage, mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice);
   mShuju.MA(middleDatas, 2, symbol, PERIOD_D1, mIndicatorInput.MiddleMaArrage, mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice);
   if(shortDatas[1] > middleDatas[1] && middleDatas[1] > longDatas[1]) {
      mData.DayValue = "均线多头排列";
      mData.Bulls[3] = "true";
   } else if(shortDatas[1] < middleDatas[1] && middleDatas[1] < longDatas[1]) {
      mData.DayValue = "均线空头排列";
      mData.Bulls[3] = "false";
   } else {
      mData.DayValue = "均线排列不明";
      mData.Bulls[3] = "NULL";
   }
   return mData;
}

/// @brief 识别指定品种在 M30、H1、H4、D1 的 K 线形态。
/// @param symbol 要分析的交易品种。
/// @return 每个周期首个命中的形态名称和对应多空方向。
IndicatorData ApiHelper::getCandlePattern(string symbol) {
   ENUM_TIMEFRAMES times[] =  {PERIOD_M30, PERIOD_H1, PERIOD_H4, PERIOD_D1};
   IndicatorData mData;
   mData.Label = "形态";
   for(int i = 0; i < times.Size(); i++) {
      ENUM_TIMEFRAMES time = times[i];
      CandlePatternResult mResult = mCCandlePattern.check(time, symbol);
      if(time == PERIOD_M30) {
         mData.ThirtyMinuteValue = mResult.candlePatterns;
         mData.Bulls[0] = mResult.isbullMarket;
      } else if(time == PERIOD_H1) {
         mData.HourValue = mResult.candlePatterns;
         mData.Bulls[1] = mResult.isbullMarket;
      } else if(time == PERIOD_H4) {
         mData.FourHourValue = mResult.candlePatterns;
         mData.Bulls[2] = mResult.isbullMarket;
      } else if(time == PERIOD_D1) {
         mData.DayValue = mResult.candlePatterns;
         mData.Bulls[3] = mResult.isbullMarket;
      }
   }
   return mData;
};


/// @brief 受控读取均线缓冲区，失败时不保留部分数据。
/// @param values 输出时间序列数组，索引 0 为当前 K 线、索引 1 为最近已收盘 K 线。
/// @param count 请求的 K 线根数。
/// @param symbol 交易品种。
/// @param timeframe 指标周期。
/// @param maPeriod 均线计算周期，单位为 K 线根数。
/// @return 完整读取所需数量时返回 true，否则返回 false。
bool ApiHelper::TryCopyMa(double &values[], int count, string symbol, ENUM_TIMEFRAMES timeframe, int maPeriod) {
   ArrayFree(values);
   if(count <= 0 || maPeriod <= 0) return false;
   ResetLastError();
   int handle = iMA(symbol, timeframe, maPeriod, mIndicatorInput.maCrossShift, mIndicatorInput.maCrossMethod, mIndicatorInput.maCrossApply);
   if(handle == INVALID_HANDLE) return false;
   if(BarsCalculated(handle) < count) {
      IndicatorRelease(handle);
      return false;
   }
   ArraySetAsSeries(values, true);
   ResetLastError();
   int copied = CopyBuffer(handle, 0, 0, count, values);
   IndicatorRelease(handle);
   if(copied != count) {
      ArrayFree(values);
      return false;
   }
   return true;
}

/// @brief 受控读取 MACD 的 0=MAIN_LINE、1=SIGNAL_LINE 缓冲区，失败时不保留部分数据。
/// @param mainValues 输出主线时间序列数组。
/// @param signalValues 输出信号线时间序列数组。
/// @param count 请求的 K 线根数。
/// @param symbol 交易品种。
/// @param timeframe 指标周期。
/// @return 两个缓冲区均完整读取所需数量时返回 true，否则返回 false。
bool ApiHelper::TryCopyMacd(double &mainValues[], double &signalValues[], int count, string symbol, ENUM_TIMEFRAMES timeframe) {
   ArrayFree(mainValues);
   ArrayFree(signalValues);
   if(count <= 0 || mIndicatorInput.MacdFast <= 0 || mIndicatorInput.MacdSlow <= 0 || mIndicatorInput.MacdSignal <= 0) return false;
   ResetLastError();
   int handle = iMACD(symbol, timeframe, mIndicatorInput.MacdFast, mIndicatorInput.MacdSlow, mIndicatorInput.MacdSignal, mIndicatorInput.macdApplyPrice);
   if(handle == INVALID_HANDLE) return false;
   if(BarsCalculated(handle) < count) {
      IndicatorRelease(handle);
      return false;
   }
   ArraySetAsSeries(mainValues, true);
   ArraySetAsSeries(signalValues, true);
   ResetLastError();
   int mainCopied = CopyBuffer(handle, 0, 0, count, mainValues);
   int signalCopied = CopyBuffer(handle, 1, 0, count, signalValues);
   IndicatorRelease(handle);
   if(mainCopied != count || signalCopied != count) {
      ArrayFree(mainValues);
      ArrayFree(signalValues);
      return false;
   }
   return true;
}

/// @brief 统计指定品种四个周期最近已收盘快慢均线的多空关系。
/// @param symbol 要分析的交易品种。
/// @return 短均线高于长均线为多、低于长均线为空、重合或数据不可用为中性。
IndicatorData ApiHelper::getMaCross(string symbol) {
   double shortDatas[];
   double longDatas[];
   IndicatorData  mData;
   mData.Label = "均线关系";
   TryCopyMa(shortDatas, 2, symbol, PERIOD_M30, mIndicatorInput.ShortMaCross);
   TryCopyMa(longDatas, 2, symbol, PERIOD_M30, mIndicatorInput.LongMaCross);
   if(ArraySize(shortDatas) < 2 || ArraySize(longDatas) < 2 || !MathIsValidNumber(shortDatas[1]) || !MathIsValidNumber(longDatas[1])) {
      mData.ThirtyMinuteValue = "数据不可用";
      mData.Bulls[0] = "NULL";
   } else if(shortDatas[1] > longDatas[1]) {
      mData.ThirtyMinuteValue = "多头关系";
      mData.Bulls[0] = "true";
   } else if(shortDatas[1] < longDatas[1]) {
      mData.ThirtyMinuteValue = "空头关系";
      mData.Bulls[0] = "false";
   } else {
      mData.ThirtyMinuteValue = "均线重合";
      mData.Bulls[0] = "NULL";
   }
   TryCopyMa(shortDatas, 2, symbol, PERIOD_H1, mIndicatorInput.ShortMaCross);
   TryCopyMa(longDatas, 2, symbol, PERIOD_H1, mIndicatorInput.LongMaCross);
   if(ArraySize(shortDatas) < 2 || ArraySize(longDatas) < 2 || !MathIsValidNumber(shortDatas[1]) || !MathIsValidNumber(longDatas[1])) {
      mData.HourValue = "数据不可用";
      mData.Bulls[1] = "NULL";
   } else if(shortDatas[1] > longDatas[1]) {
      mData.HourValue = "多头关系";
      mData.Bulls[1] = "true";
   } else if(shortDatas[1] < longDatas[1]) {
      mData.HourValue = "空头关系";
      mData.Bulls[1] = "false";
   } else {
      mData.HourValue = "均线重合";
      mData.Bulls[1] = "NULL";
   }
   TryCopyMa(shortDatas, 2, symbol, PERIOD_H4, mIndicatorInput.ShortMaCross);
   TryCopyMa(longDatas, 2, symbol, PERIOD_H4, mIndicatorInput.LongMaCross);
   if(ArraySize(shortDatas) < 2 || ArraySize(longDatas) < 2 || !MathIsValidNumber(shortDatas[1]) || !MathIsValidNumber(longDatas[1])) {
      mData.FourHourValue = "数据不可用";
      mData.Bulls[2] = "NULL";
   } else if(shortDatas[1] > longDatas[1]) {
      mData.FourHourValue = "多头关系";
      mData.Bulls[2] = "true";
   } else if(shortDatas[1] < longDatas[1]) {
      mData.FourHourValue = "空头关系";
      mData.Bulls[2] = "false";
   } else {
      mData.FourHourValue = "均线重合";
      mData.Bulls[2] = "NULL";
   }
   TryCopyMa(shortDatas, 2, symbol, PERIOD_D1, mIndicatorInput.ShortMaCross);
   TryCopyMa(longDatas, 2, symbol, PERIOD_D1, mIndicatorInput.LongMaCross);
   if(ArraySize(shortDatas) < 2 || ArraySize(longDatas) < 2 || !MathIsValidNumber(shortDatas[1]) || !MathIsValidNumber(longDatas[1])) {
      mData.DayValue = "数据不可用";
      mData.Bulls[3] = "NULL";
   } else if(shortDatas[1] > longDatas[1]) {
      mData.DayValue = "多头关系";
      mData.Bulls[3] = "true";
   } else if(shortDatas[1] < longDatas[1]) {
      mData.DayValue = "空头关系";
      mData.Bulls[3] = "false";
   } else {
      mData.DayValue = "均线重合";
      mData.Bulls[3] = "NULL";
   }
   return mData;
}
//+------------------------------------------------------------------+
/// @brief 统计指定品种四个周期最近已收盘 MACD 主线与信号线的多空关系。
/// @param symbol 要分析的交易品种。
/// @return 主线高于信号线为多、低于信号线为空、重合或数据不可用为中性。
IndicatorData ApiHelper::getMacdCross(string symbol) {
   double Fast[];
   double Slow[];
   IndicatorData demo;
   demo.Label = "macd关系";
   TryCopyMacd(Slow, Fast, 2, symbol, PERIOD_M30);
   if(ArraySize(Slow) < 2 || ArraySize(Fast) < 2 || !MathIsValidNumber(Slow[1]) || !MathIsValidNumber(Fast[1])) {
      demo.ThirtyMinuteValue = "数据不可用";
      demo.Bulls[0] = "NULL";
   } else if(Slow[1] > Fast[1]) {
      demo.ThirtyMinuteValue = "多头关系";
      demo.Bulls[0] = "true";
   } else if(Slow[1] < Fast[1]) {
      demo.ThirtyMinuteValue = "空头关系";
      demo.Bulls[0] = "false";
   } else {
      demo.ThirtyMinuteValue = "双线重合";
      demo.Bulls[0] = "NULL";
   }
   TryCopyMacd(Slow, Fast, 2, symbol, PERIOD_H1);
   if(ArraySize(Slow) < 2 || ArraySize(Fast) < 2 || !MathIsValidNumber(Slow[1]) || !MathIsValidNumber(Fast[1])) {
      demo.HourValue = "数据不可用";
      demo.Bulls[1] = "NULL";
   } else if(Slow[1] > Fast[1]) {
      demo.HourValue = "多头关系";
      demo.Bulls[1] = "true";
   } else if(Slow[1] < Fast[1]) {
      demo.HourValue = "空头关系";
      demo.Bulls[1] = "false";
   } else {
      demo.HourValue = "双线重合";
      demo.Bulls[1] = "NULL";
   }
   TryCopyMacd(Slow, Fast, 2, symbol, PERIOD_H4);
   if(ArraySize(Slow) < 2 || ArraySize(Fast) < 2 || !MathIsValidNumber(Slow[1]) || !MathIsValidNumber(Fast[1])) {
      demo.FourHourValue = "数据不可用";
      demo.Bulls[2] = "NULL";
   } else if(Slow[1] > Fast[1]) {
      demo.FourHourValue = "多头关系";
      demo.Bulls[2] = "true";
   } else if(Slow[1] < Fast[1]) {
      demo.FourHourValue = "空头关系";
      demo.Bulls[2] = "false";
   } else {
      demo.FourHourValue = "双线重合";
      demo.Bulls[2] = "NULL";
   }
   TryCopyMacd(Slow, Fast, 2, symbol, PERIOD_D1);
   if(ArraySize(Slow) < 2 || ArraySize(Fast) < 2 || !MathIsValidNumber(Slow[1]) || !MathIsValidNumber(Fast[1])) {
      demo.DayValue = "数据不可用";
      demo.Bulls[3] = "NULL";
   } else if(Slow[1] > Fast[1]) {
      demo.DayValue = "多头关系";
      demo.Bulls[3] = "true";
   } else if(Slow[1] < Fast[1]) {
      demo.DayValue = "空头关系";
      demo.Bulls[3] = "false";
   } else {
      demo.DayValue = "双线重合";
      demo.Bulls[3] = "NULL";
   }
   return demo;
}
/// @brief 统计指定品种四个周期最近已收盘 MACD 主线的零轴位置。
/// @param symbol 要分析的交易品种。
/// @return 主线在零轴上方时为多、下方时为空、等于零时为中性。
IndicatorData ApiHelper::getMacdZero(string symbol) {
   double Fast[];
   double Slow[];
   IndicatorData demo;
   demo.Label = "macd0轴";
   mShuju.MACD(Slow, Fast, 2, symbol, PERIOD_M30, mIndicatorInput.MacdFast, mIndicatorInput.MacdSlow, mIndicatorInput.MacdSignal, mIndicatorInput.macdApplyPrice);
   if(Slow[1] > 0) {
      demo.ThirtyMinuteValue = "0轴上方";
      demo.Bulls[0] = "true";
   } else if(Slow[1] < 0) {
      demo.ThirtyMinuteValue = "0轴下方";
      demo.Bulls[0] = "false";
   } else {
      demo.ThirtyMinuteValue = "位于0轴";
      demo.Bulls[0] = "NULL";
   }
   mShuju.MACD(Slow, Fast, 2, symbol, PERIOD_H1, mIndicatorInput.MacdFast, mIndicatorInput.MacdSlow, mIndicatorInput.MacdSignal, mIndicatorInput.macdApplyPrice);
   if(Slow[1] > 0) {
      demo.HourValue = "0轴上方";
      demo.Bulls[1] = "true";
   } else if(Slow[1] < 0) {
      demo.HourValue = "0轴下方";
      demo.Bulls[1] = "false";
   } else {
      demo.HourValue = "位于0轴";
      demo.Bulls[1] = "NULL";
   }
   mShuju.MACD(Slow, Fast, 2, symbol, PERIOD_H4, mIndicatorInput.MacdFast, mIndicatorInput.MacdSlow, mIndicatorInput.MacdSignal, mIndicatorInput.macdApplyPrice);
   if(Slow[1] > 0) {
      demo.FourHourValue = "0轴上方";
      demo.Bulls[2] = "true";
   } else if(Slow[1] < 0) {
      demo.FourHourValue = "0轴下方";
      demo.Bulls[2] = "false";
   } else {
      demo.FourHourValue = "位于0轴";
      demo.Bulls[2] = "NULL";
   }
   mShuju.MACD(Slow, Fast, 2, symbol, PERIOD_D1, mIndicatorInput.MacdFast, mIndicatorInput.MacdSlow, mIndicatorInput.MacdSignal, mIndicatorInput.macdApplyPrice);
   if(Slow[1] > 0) {
      demo.DayValue = "0轴上方";
      demo.Bulls[3] = "true";
   } else if(Slow[1] < 0) {
      demo.DayValue = "0轴下方";
      demo.Bulls[3] = "false";
   } else {
      demo.DayValue = "位于0轴";
      demo.Bulls[3] = "NULL";
   }
   return demo;
}
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 执行外部 API 请求并分发到对应交易或查询逻辑。
/// @param txt API 路径和查询参数文本。
string ApiHelper::Execute(string txt) {
   if(txt == StringConsts::ACCOUNTBALANCE()) {
      double a = AccountInfoDouble(ACCOUNT_BALANCE);
      string res = DoubleToString(a, 2);
      return res;
   } else if(txt == StringConsts::CloseAllBuyOrder()) {
      mJiaoyi.closeallbuy(Symbol(), mMagic);
      return "OK";
   } else if(txt == StringConsts::CloseAllSellOrder()) {
      mJiaoyi.closeallsell(Symbol(), mMagic);
      return "OK";
   } else if(txt == StringConsts::CloseAllOrder()) {
      mJiaoyi.closeall(Symbol(), mMagic);
      return "OK";
   } else if(txt == StringConsts::Buy()) {
      Buy();
   } else if(txt == StringConsts::Sell()) {
      Sell();
   } else if(txt == StringConsts::GetIndicatorData() ||
             StringFind(txt, StringConsts::GetIndicatorData() + "?Symbol=") == 0) {
      string symbol = Symbol();
      string prefix = StringConsts::GetIndicatorData() + "?Symbol=";
      if(StringFind(txt, prefix) == 0) {
         symbol = StringSubstr(txt, StringLen(prefix));
         StringTrimLeft(symbol);
         StringTrimRight(symbol);
      }
      if(symbol == "" || !SymbolSelect(symbol, true)) {
         return "{\"Error\":\"SymbolUnavailable\"}";
      }
      string result = Indicator(symbol);
      return result;
   } else if(StringConsts::StartWith(txt, StringConsts::SetAllTp())) {
      string data =  StringConsts::getData(txt);
      double tpLoss = StringToDouble(data);
      return "Test";
   } else if( (txt== StringConsts::GuaBuy())) {
      string data =  StringConsts::getData(txt);
      double guaPrice=StringToDouble(data);

      GuaModelEntity mGuaModel;


      string st = InteractionHelper::GetData();
      CJAVal js(NULL, jtUNDEF);
      bool b;
      js.Clear();
      b = js.Deserialize(st);
      if(!b) {
         return "";
      }
      bool IsFixedPosition = js["PositionSet"].getBool("IsFixedPosition");
      bool IsPercentage = js["PositionSet"].getBool("IsPercentage");
      double lot = 0;
      if(IsFixedPosition) {
         lot = js["PositionSet"].getDouble("FixedPositionValue");
      } else if(IsPercentage) {
         int percent = js["PositionSet"].getInt("PercentageValue");
         double account = AccountInfoDouble(ACCOUNT_BALANCE);
         lot =   mUtil.GetLot(percent, account);
      }
      int sl = js.getInt("StopLossPoint");
      int tp = js.getInt("ProfitPoint");




      mGuaModel.GuaLot = lot;
      mGuaModel.GuaSl = sl;
      mGuaModel.GuaTp = tp;
      mGuaModel.GuaStartPrice =guaPrice;
      BuyGua(mGuaModel);

   } else if( (txt==StringConsts::GuaSell())) {
      string data =  StringConsts::getData(txt);
      double guaPrice=StringToDouble(data);
      GuaModelEntity mGuaModel;


      string st = InteractionHelper::GetData();
      CJAVal js(NULL, jtUNDEF);
      bool b;
      js.Clear();
      b = js.Deserialize(st);
      if(!b) {
         return "";
      }
      bool IsFixedPosition = js["PositionSet"].getBool("IsFixedPosition");
      bool IsPercentage = js["PositionSet"].getBool("IsPercentage");
      double lot = 0;
      if(IsFixedPosition) {
         lot = js["PositionSet"].getDouble("FixedPositionValue");
      } else if(IsPercentage) {
         int percent = js["PositionSet"].getInt("PercentageValue");
         double account = AccountInfoDouble(ACCOUNT_BALANCE);
         lot =   mUtil.GetLot(percent, account);
      }
      int sl = js.getInt("StopLossPoint");
      int tp = js.getInt("ProfitPoint");




      mGuaModel.GuaLot =lot;
      mGuaModel.GuaSl = sl;
      mGuaModel.GuaTp = tp;
      mGuaModel.GuaStartPrice = guaPrice;
      SellGua(mGuaModel);

   } else if(StringConsts::StartWith(txt,StringConsts::UpBreakBuy())) {
//上实破多单
      string data=StringConsts::getData(txt );
      CJAVal js(NULL,jtUNDEF);
      js.Clear();
      bool deserializeSucces=js.Deserialize(data);
      if(!deserializeSucces) {
         return "反序列化失败";
      } else {
         string tag=UpRealBreakBuyDec;
         string strategyId=js.getString("StrategyId");
         tag=strategyId+"_"+UpRealBreakBuyDec;
         bool isexists = mhua.ExistsObj(tag);
         if(!isexists) {
            MqlRates datas[];
            mShuju.getrates(datas, 2);
            double point= SymbolInfoDouble(Symbol(), SYMBOL_POINT);
            double upbreakPrice = datas[1].close + 500* point* mInputModel.Rate;
            //向上突破
            printf(DoubleToString(upbreakPrice));
            mhua.hengxian(tag, upbreakPrice);
         }
         return tag;
      }
   } else if(StringConsts::StartWith(txt,StringConsts::DownBreakSell())) {
//下实破空单
      string data=StringConsts::getData(txt );
      CJAVal js(NULL,jtUNDEF);
      js.Clear();
      bool deserializeSucces=js.Deserialize(data);
      if(!deserializeSucces) {
         return "反序列化失败";
      } else {
         string tag=DownRealBreakSellDec;
         string strategyId=js.getString("StrategyId");
         tag=strategyId+"_"+DownRealBreakSellDec;
         bool isexists = mhua.ExistsObj(tag);
         if(!isexists) {
            MqlRates datas[];
            mShuju.getrates(datas, 2);
            double point= SymbolInfoDouble(Symbol(), SYMBOL_POINT);
            double downBreakPrice = datas[1].close - 500* point* mInputModel.Rate;
            //向上突破
            printf(DoubleToString(downBreakPrice));
            mhua.hengxian(tag, downBreakPrice);
         }
         return tag;
      }
   } else if(StringConsts::StartWith(txt,StringConsts::UpVirtualBreakSell())) {
//上虚破空单
      string data=StringConsts::getData(txt );
      CJAVal js(NULL,jtUNDEF);
      js.Clear();
      bool deserializeSucces=js.Deserialize(data);
      if(!deserializeSucces) {
         return "反序列化失败";
      } else {
         string tag=UpVirtualBreakSellDec;
         string strategyId=js.getString("StrategyId");
         tag=strategyId+"_"+UpVirtualBreakSellDec;
         bool isexists = mhua.ExistsObj(tag);
         if(!isexists) {
            MqlRates datas[];
            mShuju.getrates(datas, 2);
            double point= SymbolInfoDouble(Symbol(), SYMBOL_POINT);
            double downBreakPrice = datas[1].close + 500* point* mInputModel.Rate;
            //向上突破
            printf(DoubleToString(downBreakPrice));
            mhua.hengxian(tag, downBreakPrice);
         }
         return tag;
      }
   } else if(StringConsts::StartWith(txt,StringConsts::DownVirtualBreakBuy())) {
//下虚破多单
      string data=StringConsts::getData(txt );
      CJAVal js(NULL,jtUNDEF);
      js.Clear();
      bool deserializeSucces=js.Deserialize(data);
      if(!deserializeSucces) {
         return "反序列化失败";
      } else {
         string tag=DownVirtualBreakBuyDec;
         string strategyId=js.getString("StrategyId");
         tag=strategyId+"_"+DownVirtualBreakBuyDec;
         bool isexists = mhua.ExistsObj(tag);
         if(!isexists) {
            MqlRates datas[];
            mShuju.getrates(datas, 2);
            double point= SymbolInfoDouble(Symbol(), SYMBOL_POINT);
            double downBreakPrice = datas[1].close - 500* point* mInputModel.Rate;
            //向上突破
            printf(DoubleToString(downBreakPrice));
            mhua.hengxian(tag, downBreakPrice);
         }
         return tag;
      }

   } else if(StringConsts::StartWith(txt,StringConsts::UpRealBeakTrendLineBuy())) {
//开始趋势线上实破多单
      string data=StringConsts::getData(txt );
      CJAVal js(NULL,jtUNDEF);
      js.Clear();
      bool deserializeSucces=js.Deserialize(data);
      if(!deserializeSucces) {
         return "反序列化失败";
      } else {
         string tag=UpRealBeakTrendLineBuyDec;
         string strategyId=js.getString("StrategyId");
         tag=strategyId+"_"+UpRealBeakTrendLineBuyDec;
         bool isexists = mhua.ExistsObj(tag);
         if(!isexists) {
            MqlRates datas[60];
            mShuju.getrates(datas, 60,Symbol(),PERIOD_CURRENT,true);
            double point= SymbolInfoDouble(Symbol(), SYMBOL_POINT);
            double downBreakPrice = datas[58].close + 150* point* mInputModel.Rate;
            //向上突破
            printf(DoubleToString(downBreakPrice));
            mhua.qushixian(tag, datas[0].time,downBreakPrice,datas[59].time,downBreakPrice,1,1);
         }
         return tag;
      }
   } else if(StringConsts::StartWith(txt,StringConsts::DownRealBreakTrendLineSell())) {
//开始趋势线向下突破空单
      string data=StringConsts::getData(txt );
      CJAVal js(NULL,jtUNDEF);
      js.Clear();
      bool deserializeSucces=js.Deserialize(data);
      if(!deserializeSucces) {
         return "反序列化失败";
      } else {
         string tag=DownRealBreakTrendLineSellDec;
         string strategyId=js.getString("StrategyId");
         tag=strategyId+"_"+tag;
         bool isexists = mhua.ExistsObj(tag);
         if(!isexists) {
            MqlRates datas[];
            mShuju.getrates(datas, 60);
            double point= SymbolInfoDouble(Symbol(), SYMBOL_POINT);
            double downBreakPrice = datas[1].close - 500* point* mInputModel.Rate;
            //向下突破空单
            printf(DoubleToString(downBreakPrice));
            mhua.qushixian(tag, datas[0].time,downBreakPrice,datas[59].time,downBreakPrice,1,1);
         }
         return tag;
      }
   } else if(StringConsts::StartWith(txt,StringConsts::DownVirtualBreakTrendLineBuy())) {
//开始趋势线下虚破多单
      string data=StringConsts::getData(txt );
      CJAVal js(NULL,jtUNDEF);
      js.Clear();
      bool deserializeSucces=js.Deserialize(data);
      if(!deserializeSucces) {
         return "反序列化失败";
      } else {
         string tag=DownVirtualBreakTrendLineBuyDec;
         string strategyId=js.getString("StrategyId");
         tag=strategyId+"_"+tag;
         bool isexists = mhua.ExistsObj(tag);
         if(!isexists) {
            MqlRates datas[];
            mShuju.getrates(datas, 60);
            double point= SymbolInfoDouble(Symbol(), SYMBOL_POINT);
            double downBreakPrice = datas[1].close - 500* point* mInputModel.Rate;
            //下虚破多单
            printf(DoubleToString(downBreakPrice));
            //mhua.hengxian(tag, downBreakPrice);
            mhua.qushixian(tag, datas[0].time,downBreakPrice,datas[59].time,downBreakPrice,1,1);
         }
         return tag;
      }
   } else if(StringConsts::StartWith(txt,StringConsts::UpVirtualBreakTrendLineSell())) {
//开始趋势线上虚破空单
      string data=StringConsts::getData(txt );
      CJAVal js(NULL,jtUNDEF);
      js.Clear();
      bool deserializeSucces=js.Deserialize(data);
      if(!deserializeSucces) {
         return "反序列化失败";
      } else {
         string tag=UpVirtualBreakTrendLineSellDec;
         string strategyId=js.getString("StrategyId");
         tag=strategyId+"_"+tag;
         bool isexists = mhua.ExistsObj(tag);
         if(!isexists) {
            MqlRates datas[];
            mShuju.getrates(datas, 60);
            double point= SymbolInfoDouble(Symbol(), SYMBOL_POINT);
            double downBreakPrice = datas[0].close + 200* point* mInputModel.Rate;
            //向上突破
            printf(DoubleToString(downBreakPrice));
            mhua.qushixian(tag, datas[0].time,downBreakPrice,datas[59].time,downBreakPrice,1,1);
         }
         return tag;
      }
   } else if(StringConsts::StartWith(txt,StringConsts::TestInfo())) {
      TestInfo();
   } else if(StringConsts::StartWith(txt,"/api/BuyWithDriftStopLoss?")) {
      int pos = StringFind(txt,"?");
      if(pos < 0)
         return "";

      string query = StringSubstr(txt,pos+1);

      string params[];
      int count = StringSplit(query,'&',params);

      string mSymbol=Symbol();
      double Lot=0;
      double Sl=0;
      double tpPoint=(double)mInputModel.AutoTpPoint;

      for(int i=0;i<count;i++) {
         string kv[];
         int n = StringSplit(params[i],'=',kv);
         if(n!=2) continue;

         if(kv[0]=="Symbol" && kv[1]!="")
            mSymbol = kv[1];

         if(kv[0]=="Lot")
            Lot = StringToDouble(kv[1]);

         if(kv[0]=="Sl" || kv[0]=="StopLossPrice" || kv[0]=="StopLoss")
            Sl = StringToDouble(kv[1]);

         if(kv[0]=="ProfitPoint" || kv[0]=="TpPoint" || kv[0]=="Tp")
            tpPoint = StringToDouble(kv[1]);
      }

      return BuyWithDriftStopLoss(mSymbol, Lot, Sl, mInputModel.DriftPoint, mInputModel.StopLossPoint, tpPoint);
   } else if(StringConsts::StartWith(txt,"/api/SellWithDriftStopLoss?")) {
      int pos = StringFind(txt,"?");
      if(pos < 0)
         return "";

      string query = StringSubstr(txt,pos+1);

      string params[];
      int count = StringSplit(query,'&',params);

      string mSymbol=Symbol();
      double Lot=0;
      double Sl=0;
      double tpPoint=(double)mInputModel.AutoTpPoint;

      for(int i=0;i<count;i++) {
         string kv[];
         int n = StringSplit(params[i],'=',kv);
         if(n!=2) continue;

         if(kv[0]=="Symbol" && kv[1]!="")
            mSymbol = kv[1];

         if(kv[0]=="Lot")
            Lot = StringToDouble(kv[1]);

         if(kv[0]=="Sl" || kv[0]=="StopLossPrice" || kv[0]=="StopLoss")
            Sl = StringToDouble(kv[1]);

         if(kv[0]=="ProfitPoint" || kv[0]=="TpPoint" || kv[0]=="Tp")
            tpPoint = StringToDouble(kv[1]);
      }

      return SellWithDriftStopLoss(mSymbol, Lot, Sl, mInputModel.DriftPoint, mInputModel.StopLossPoint, tpPoint);
   } else if(StringConsts::StartWith(txt,StringConsts::Buy()+"?")) {


      int pos = StringFind(txt,"?");
      if(pos < 0)
         return "";

      string query = StringSubstr(txt,pos+1);

      string params[];
      int count = StringSplit(query,'&',params);

      string mSymbol="";
      double Lot=0;
      double Sl=0;

      for(int i=0;i<count;i++) {
         string kv[];
         int n = StringSplit(params[i],'=',kv);
         if(n!=2) continue;

         if(kv[0]=="Symbol")
            mSymbol = kv[1];

         if(kv[0]=="Lot")
            Lot = StringToDouble(kv[1]);

         if(kv[0]=="Sl")
            Sl = StringToDouble(kv[1]);
      }

      Print("Symbol=",mSymbol);
      Print("Lot=",Lot);
      Print("Sl=",Sl);
      int digits = (int)SymbolInfoInteger(mSymbol, SYMBOL_DIGITS);
      double stopLoss = NormalizeDouble(Sl, digits);
      mJiaoyi.buyWithPrice(mSymbol,Lot,stopLoss,0,"",mInputModel.Magic);

   }   else if(StringConsts::StartWith(txt,StringConsts::Sell()+"?")) {
      int pos = StringFind(txt,"?");
      if(pos < 0)
         return "";

      string query = StringSubstr(txt,pos+1);

      string params[];
      int count = StringSplit(query,'&',params);

      string mSymbol="";
      double Lot=0;
      double Sl=0;

      for(int i=0;i<count;i++) {
         string kv[];
         int n = StringSplit(params[i],'=',kv);
         if(n!=2) continue;

         if(kv[0]=="Symbol")
            mSymbol = kv[1];

         if(kv[0]=="Lot")
            Lot = StringToDouble(kv[1]);

         if(kv[0]=="Sl")
            Sl = StringToDouble(kv[1]);
      }

      Print("Symbol=",mSymbol);
      Print("Lot=",Lot);
      Print("Sl=",Sl);
      int digits = (int)SymbolInfoInteger(mSymbol, SYMBOL_DIGITS);
      double stopLoss = NormalizeDouble(Sl, digits);
      mJiaoyi.sellWithPrice(mSymbol,Lot,stopLoss,0,"",mInputModel.Magic);
   }   else if(StringConsts::StartWith(txt,StringConsts::GuaBuy()+"?")) {
      int pos = StringFind(txt,"?");
      if(pos < 0)
         return "";

      string query = StringSubstr(txt,pos+1);

      string params[];
      int count = StringSplit(query,'&',params);

      string mSymbol="";
      double Lot=0;
      double Sl=0;
      double Price=0;

      for(int i=0;i<count;i++) {
         string kv[];
         int n = StringSplit(params[i],'=',kv);
         if(n!=2) continue;

         if(kv[0]=="Symbol")
            mSymbol = kv[1];

         if(kv[0]=="Lot")
            Lot = StringToDouble(kv[1]);

         if(kv[0]=="Sl")
            Sl = StringToDouble(kv[1]);

         if(kv[0]=="Price")
            Price = StringToDouble(kv[1]);
      }

      Print("GuaBuy Symbol=",mSymbol);
      Print("GuaBuy Lot=",Lot);
      Print("GuaBuy Sl=",Sl);
      Print("GuaBuy Price=",Price);
      int digits = (int)SymbolInfoInteger(mSymbol, SYMBOL_DIGITS);
      double stopLoss = NormalizeDouble(Sl, digits);
      double guaPrice = NormalizeDouble(Price, digits);
      mJiaoyi.buyguaWithSlPriceAndTpPrice(guaPrice, mSymbol, Lot, stopLoss, 0, "挂多单", mInputModel.Magic);
      return "挂多单成功";

   }   else if(StringConsts::StartWith(txt,StringConsts::GuaSell()+"?")) {
      int pos = StringFind(txt,"?");
      if(pos < 0)
         return "";

      string query = StringSubstr(txt,pos+1);

      string params[];
      int count = StringSplit(query,'&',params);

      string mSymbol="";
      double Lot=0;
      double Sl=0;
      double Price=0;

      for(int i=0;i<count;i++) {
         string kv[];
         int n = StringSplit(params[i],'=',kv);
         if(n!=2) continue;

         if(kv[0]=="Symbol")
            mSymbol = kv[1];

         if(kv[0]=="Lot")
            Lot = StringToDouble(kv[1]);

         if(kv[0]=="Sl")
            Sl = StringToDouble(kv[1]);

         if(kv[0]=="Price")
            Price = StringToDouble(kv[1]);
      }

      Print("GuaSell Symbol=",mSymbol);
      Print("GuaSell Lot=",Lot);
      Print("GuaSell Sl=",Sl);
      Print("GuaSell Price=",Price);
      int digits = (int)SymbolInfoInteger(mSymbol, SYMBOL_DIGITS);
      double stopLoss = NormalizeDouble(Sl, digits);
      double guaPrice = NormalizeDouble(Price, digits);
      mJiaoyi.sellguaWithSlPriceAndTpPrice(guaPrice, mSymbol, Lot, stopLoss, 0, "挂空单", mInputModel.Magic);
      return "挂空单成功";
   }



   return "";
}
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void ApiHelper::Buy() {
   string st = InteractionHelper::GetData();
   CJAVal js(NULL, jtUNDEF);
   bool b;
   js.Clear();
   b = js.Deserialize(st);
   if(!b) {
      return ;
   }
   bool IsFixedPosition = js["PositionSet"].getBool("IsFixedPosition");
   bool IsPercentage = js["PositionSet"].getBool("IsPercentage");
   double lot = 0;
   if(IsFixedPosition) {
      lot = js["PositionSet"].getDouble("FixedPositionValue");
   } else if(IsPercentage) {
      int percent = js["PositionSet"].getInt("PercentageValue");
      double account = AccountInfoDouble(ACCOUNT_BALANCE);
      lot =   mUtil.GetLot(percent, account);
   }
   int sl = js.getInt("StopLossPoint");
   int tp = js.getInt("ProfitPoint");
   datetime now = TimeCurrent();
   MqlDateTime datestruct1;
   TimeToStruct(now, datestruct1);
   StringReplace( mInputModel.CanOpenOrderMinutes," ","");




   mJiaoyi.buy(Symbol(), lot, sl, tp, mInputModel.Rate, "Buy Order", mMagic);

}
//+------------------------------------------------------------------+
ApiHelper::ApiHelper(int magic) {
   Tp=500;
   InteractionHelper::Test();
   mMagic = magic;
}
//+------------------------------------------------------------------+
void ApiHelper::Sell() {
   string st = InteractionHelper::GetData();
   CJAVal js(NULL, jtUNDEF);
   bool b;
   js.Clear();
   b = js.Deserialize(st);
   if(!b) {
      return ;
   }
   bool IsFixedPosition = js["PositionSet"].getBool("IsFixedPosition");
   bool IsPercentage = js["PositionSet"].getBool("IsPercentage");
   double lot = 0;
   if(IsFixedPosition) {
      lot = js["PositionSet"].getDouble("FixedPositionValue");
   } else if(IsPercentage) {
      int percent = js["PositionSet"].getInt("PercentageValue");
      double account = AccountInfoDouble(ACCOUNT_BALANCE);
      lot = mUtil.GetLot(percent, account);
   }
   int sl = js.getInt("StopLossPoint");
   int tp = js.getInt("ProfitPoint");
   datetime now = TimeCurrent();
   MqlDateTime datestruct1;
   TimeToStruct(now, datestruct1);
   bool isFind = CanOpenOrderTimes.Search(datestruct1.min)>-1;
   StringReplace( mInputModel.CanOpenOrderMinutes," ","");
#ifdef _DEBUG
   isFind=true;
#endif
//if(isFind&&mInputModel.CanOpenOrderMinutes!="") {
   mJiaoyi.sell(Symbol(), lot, sl, tp, mInputModel.Rate, "Sell Order", Magic);
//} else {
// MessageBox("没有收线 不能开仓");
//}
}
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 汇总指定品种的全部行情分析指标并序列化为 JSON。
/// @param symbol 要分析的交易品种。
/// @return 包含 M30、H1、H4、D1 指标快照的 JSON 数组。
string ApiHelper::Indicator(string symbol) {
   printf("开始获取指标数据");
   IndicatorData mData[6];
   IndicatorData candle = getCandlePattern(symbol);
   mData[0] = candle;
   IndicatorData rsi =  getRsi(symbol);
   mData[1] = rsi;
   IndicatorData macdZero = getMacdZero(symbol);
   mData[2] = macdZero;
   IndicatorData macdCross = getMacdCross(symbol);
   mData[3] = macdCross;
   IndicatorData maCross = getMaCross(symbol);
   mData[4] = maCross;
   IndicatorData maArrage = getMaArrage(symbol);
   mData[5] = maArrage;
   string result =   convertToJson(mData);
   printf("指标数据是:");
   printf(result);
   return result;
}
/// @brief 统计指定品种四个周期最近已收盘 K 线的 RSI 值。
/// @param symbol 要分析的交易品种。
/// @return RSI 大于 50 为多、小于 50 为空、等于 50 为中性的指标数据。
IndicatorData ApiHelper::getRsi(string symbol) {
   double datas[];
   IndicatorData  demo;
   demo.Label = "RsiValue";
   double rsiData[];
   mShuju.RSI(rsiData, 2, symbol, PERIOD_M30, mIndicatorInput.rsiPeriod,  mIndicatorInput.rsiAppliedPrice);
   if(rsiData[1] > 50) {
      demo.Bulls[0] = "true";
   } else if(rsiData[1] < 50) {
      demo.Bulls[0] = "false";
   } else {
      demo.Bulls[0] = "NULL";
   }
   demo.ThirtyMinuteValue = DoubleToString(rsiData[1]);
   mShuju.RSI(datas, 2, symbol, PERIOD_H1, mIndicatorInput.rsiPeriod, mIndicatorInput.rsiAppliedPrice);
   if(datas[1] > 50) {
      demo.Bulls[1] = "true";
   } else if(datas[1] < 50) {
      demo.Bulls[1] = "false";
   } else {
      demo.Bulls[1] = "NULL";
   }
   demo.HourValue = DoubleToString(datas[1]);
   mShuju.RSI(rsiData, 2, symbol, PERIOD_H4,  mIndicatorInput.rsiPeriod,  mIndicatorInput.rsiAppliedPrice);
   if(rsiData[1] > 50) {
      demo.Bulls[2] = "true";
   } else if(rsiData[1] < 50) {
      demo.Bulls[2] = "false";
   } else {
      demo.Bulls[2] = "NULL";
   }
   demo.FourHourValue = DoubleToString(rsiData[1]);
   mShuju.RSI(rsiData, 2, symbol, PERIOD_D1,  mIndicatorInput.rsiPeriod,  mIndicatorInput.rsiAppliedPrice);
   if(rsiData[1] > 50) {
      demo.Bulls[3] = "true";
   } else if(rsiData[1] < 50) {
      demo.Bulls[3] = "false";
   } else {
      demo.Bulls[3] = "NULL";
   }
   demo.DayValue = DoubleToString(rsiData[1]);
   return  demo;
}
//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void ApiHelper::setIndicatorInput(IndicatorInput & m) {
   mIndicatorInput = m;
}
//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
string ApiHelper::convertToJson(IndicatorData & d[]) {
   string json = "[";
   for(int i = 0; i < d.Size(); i++) {
      IndicatorData m = d[i];
      uint length = m.Bulls.Size();
      json += "{";
      json += "\"Label\":" + (m.Label == NULL ? NULL : ("\"" + m.Label + "")) + "\",";
      json += "\"ThirtyMinuteValue\":" + (m.Label == NULL ? NULL : ("\"" + m.ThirtyMinuteValue + "")) + "\",";
      json += "\"HourValue\":" + (m.Label == NULL ? NULL : ("\"" + m.HourValue + "")) + "\",";
      json += "\"FourHourValue\":" + (m.Label == NULL ? NULL : ("\"" + m.FourHourValue + "")) + "\",";
      json += "\"DayValue\":" + (m.Label == NULL ? NULL : ("\"" + m.DayValue + "\"")) + ",";
      json += "\"Bulls\":[" + jsonbool(m.Bulls[0]) + ",";
      for(int j = 1; j < m.Bulls.Size() - 1; j++) {
         json += jsonbool(m.Bulls[j]);
         json += ",";
      }
      json += jsonbool(m.Bulls[length - 1]);
      json += "]";
      json += "}";
      if(i != d.Size() - 1) {
         json += ",";
      }
   }
   json += "]";
   return json;
}
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
string  ApiHelper::jsonbool(string t) {
   if(t == "true") {
      return "true";
   } else if(t == "false") {
      return "false";
   } else {
      return "null";
   }
}
//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
//|  挂单                                                                |
//+------------------------------------------------------------------+
void ApiHelper::BuyGua(GuaModelEntity & m) {
   double slPrice = 0;
   double tpPrice = 0;
   string symbol = Symbol();
   double price =  m.GuaStartPrice;
   ulong result = mJiaoyi.buygua(price, symbol, m.GuaLot, m.GuaSl * mInputModel.Rate, m.GuaTp * mInputModel.Rate, "自定义挂单", mInputModel.Magic);
   bool isSuccess = OrderSelect(result);
   if(isSuccess) {
      slPrice = OrderGetDouble(ORDER_SL);
      tpPrice = OrderGetDouble(ORDER_TP);
   }

// else {
//   mJiaoyi.buyguaWithSlPriceAndTpPrice(price, symbol, m.GuaLot, slPrice, tpPrice, "自定义挂单", mInputModel.Magic);
//}

}
//+-----------------------------------
void ApiHelper::SellGua(GuaModelEntity & m) {
   double slPrice = 0;
   double tpPrice = 0;
   string symbol = Symbol();

   double price =  m.GuaStartPrice ;

   ulong result = mJiaoyi.sellgua(price, symbol, m.GuaLot, m.GuaSl * mInputModel.Rate, m.GuaTp * mInputModel.Rate, "自定义挂单", mInputModel.Magic);
   bool isSuccess = OrderSelect(result);
   if(isSuccess) {
      slPrice = OrderGetDouble(ORDER_SL);
      tpPrice = OrderGetDouble(ORDER_TP);
   }
//{
//   mJiaoyi.sellguaWithSlPriceAndTpPrice(price, symbol, m.GuaLot, slPrice, tpPrice, "自定义挂单", mInputModel.Magic);
//}

}






//+------------------------------------------------------------------+
//|                     设置餐数                                             |
//+------------------------------------------------------------------+
void ApiHelper::SetInputModel(InputModel &obj) {
   mInputModel = obj;
}
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void ApiHelper::CloseAllSellOrders() {
   mJiaoyi.closeallsell(Symbol(), mMagic);
}

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void ApiHelper::CloseAllBuyOrders() {
   mJiaoyi.closeallbuy(Symbol(), mMagic);
}

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void ApiHelper::ExecuteEventQueue() {
   string msymbol = Symbol();
   double mpoint =  mInputModel.Rate * SymbolInfoDouble(msymbol, SYMBOL_POINT);
   int  count = InteractionHelper::GetEventCount();
   for(int i = 0; i < count; i++) {
      int id;
      string el_name;
      long lparam;
      double dparam;
      string sparam;
      InteractionHelper::GetEvent(el_name, id, lparam, dparam, sparam);
      JSONParser *parser = new JSONParser();
      JSONValue *jv = parser.parse(sparam);
      if(jv.isObject()) {
         JSONObject *jo = jv;
         switch(id) {
         case  UpRealBreakBuy:
            UpRealBreakBuyEvent(msymbol, mpoint, sparam, jo);
            break;
         case DownRealBreakSell:
            DownRealBreakSellEvent(msymbol, mpoint, sparam, jo);
            break;
         case UpVirtualBreakSell:
            UpVirtualBreakSellEvent(msymbol, mpoint, sparam, jo);
            break;
         case DownVirtualBreakBuy:
            DownVirtualBreakBuyEvent(msymbol, mpoint, sparam, jo);
            break;
         case  UpRealBeakTrendLineBuy:
            UpRealBreakTrendLineEvent(msymbol, mpoint, sparam, jo);
            break;
         case DownRealBreakTrendLineSell:
            DownRealBreakTrendLineEvent(msymbol, mpoint, sparam, jo);
            break;
         case UpVirtualBreakTrendLineSell:
            UpVirtualTrendLineBreakEvent(msymbol, mpoint, sparam, jo);
            break;
         case DownVirtualBreakTrendLineBuy:
            DownVirtualTrendLineBreakEvent(msymbol, mpoint, sparam, jo);
            break;
         case CloseAllOrder:
            CloseAllOrders();
            break;
         case CloseAllBuyOrder:
            CloseAllBuyOrders();
            break;
         case CloseAllSellOrder:
            CloseAllSellOrders();
            break;
         }
      }
   }
}


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void ApiHelper::CloseAllOrders() {
   mJiaoyi.closeall(Symbol(), mMagic);
}




//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void ApiHelper::UpRealBreakTrendLineEvent(string msymbol, double mpoint, string data, JSONObject *jo) {
   bool isexists = mhua.ExistsObj(UpRealBeakTrendLineBuyDec);
   if(!isexists) {
      double upbreakPrice = SymbolInfoDouble(msymbol, SYMBOL_ASK) + mpoint * Tp;
      //向上突破
      MqlRates rate[];
      mShuju.getrates(rate, 30);
      double mhigh = rate[1].high + mpoint * Tp;
      mhua.qushixian(UpRealBeakTrendLineBuyDec, rate[29].time, mhigh, rate[0].time, mhigh, 1, 1);
   }
}

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void ApiHelper::DownRealBreakTrendLineEvent(string msymbol, double mpoint, string data, JSONObject *jo) {
   bool isexists = mhua.ExistsObj(DownRealBreakTrendLineSellDec);
   if(!isexists) {
      double upbreakPrice = SymbolInfoDouble(msymbol, SYMBOL_BID) + mpoint * Tp;
      //向上突破
      MqlRates rate[];
      mShuju.getrates(rate, 30);
      double mhigh = (rate[1].low - mpoint * Tp);
      mhua.qushixian(DownRealBreakTrendLineSellDec, rate[29].time, mhigh, rate[0].time, mhigh, 1, 1);
   }
}






//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void ApiHelper::UpVirtualTrendLineBreakEvent(string symbol, double mpoint, string data, JSONObject *jo) {
   bool isexists = mhua.ExistsObj(UpVirtualBreakTrendLineSellDec);
   if(!isexists) {
      double upbreakPrice = SymbolInfoDouble(symbol, SYMBOL_ASK) + mpoint * Tp;
      //向上突破
      MqlRates rate[];
      mShuju.getrates(rate, 30);
      double mhigh = (rate[1].high + mpoint * Tp);
      mhua.qushixian(UpVirtualBreakTrendLineSellDec, rate[29].time, mhigh, rate[0].time, mhigh, 1, 1);
   }
}

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void ApiHelper::DownVirtualTrendLineBreakEvent(string symbol, double point, string data, JSONObject *jo) {
   bool isexists = mhua.ExistsObj(DownVirtualBreakTrendLineBuyDec);
   if(!isexists) {
      double upbreakPrice = SymbolInfoDouble(symbol, SYMBOL_BID) + point * Tp;
      MqlRates rate[];
      mShuju.getrates(rate, 30);
      double mhigh = (rate[0].low - point * Tp);
      mhua.qushixian(DownVirtualBreakTrendLineBuyDec, rate[29].time, mhigh, rate[0].time, mhigh, 1, 1);
   }
}







//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void   ApiHelper::UpRealBreakBuyEvent(string msymbol, double mpoint, string data, JSONObject *jo) {
   bool isexists = mhua.ExistsObj(UpRealBreakBuyDec);
   if(!isexists) {
      MqlRates datas[];
      mShuju.getrates(datas, 2);
      double upbreakPrice = datas[1].close + mpoint * Tp;
      //向上突破
      printf(DoubleToString(upbreakPrice));
      mhua.hengxian(UpRealBreakBuyDec, upbreakPrice);
   }
}
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void  ApiHelper::DownRealBreakSellEvent(string msymbol, double mpoint, string data, JSONObject *jo) {
   bool isexists = mhua.ExistsObj(DownRealBreakSellDec);
   if(!isexists) {
      MqlRates datas[];
      mShuju.getrates(datas, 2);
      double upbreakPrice = datas[1].close - mpoint * Tp;
      //向上突破
      printf(DoubleToString(upbreakPrice));
      mhua.hengxian(DownRealBreakSellDec, upbreakPrice);
   }
}



//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void   ApiHelper::UpVirtualBreakSellEvent(string msymbol, double mpoint, string data, JSONObject *jo) {
   bool isexists = mhua.ExistsObj(UpVirtualBreakSellDec);
   if(!isexists) {
      MqlRates datas[];
      mShuju.getrates(datas, 2);
      double upbreakPrice = datas[1].high + mpoint * Tp;
      //向上突破
      printf(DoubleToString(upbreakPrice));
      mhua.hengxian(UpVirtualBreakSellDec, upbreakPrice);
   }
}
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void  ApiHelper::DownVirtualBreakBuyEvent(string msymbol, double mpoint, string data, JSONObject *jo) {
   bool isexists = mhua.ExistsObj(DownVirtualBreakBuyDec);
   if(!isexists) {
      MqlRates datas[];
      mShuju.getrates(datas, 2);
      double upbreakPrice = datas[1].low - mpoint * Tp;
      //向上突破
      mhua.hengxian(DownVirtualBreakBuyDec, upbreakPrice);
   }
}



//+------------------------------------------------------------------+

//+------------------------------------------------------------------+

//+------------------------------------------------------------------+

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/*
 * mSymbol: 交易品种，传空字符串时使用当前图表品种。
 * Lot: 下单手数。
 * Sl: 原始止损位价格。
 * driftPoint: 漂移点数，多单时止损位向下移动。
 * stopLossPoint: 目标止损点数，用于判断市价开多或计算挂多价。
 * tpPoint: 止盈点数，0 表示不设置止盈。
 */
string ApiHelper::BuyWithDriftStopLoss(string mSymbol, double Lot, double Sl, double driftPoint, double stopLossPoint, double tpPoint) {
   if(mSymbol == "")
      mSymbol = Symbol();

   if(Lot <= 0)
      return "Lot必须大于0";
   if(Sl <= 0)
      return "止损位必须大于0";
   if(driftPoint < 0)
      return "漂移点数不能小于0";
   if(stopLossPoint <= 0)
      return "止损点数必须大于0";

   double pricePoint = SymbolInfoDouble(mSymbol, SYMBOL_POINT) * mInputModel.Rate;
   if(pricePoint <= 0)
      return "点值无效";

   int digits = (int)SymbolInfoInteger(mSymbol, SYMBOL_DIGITS);
   double ask = SymbolInfoDouble(mSymbol, SYMBOL_ASK);
   double stopLoss = NormalizeDouble(Sl - driftPoint * pricePoint, digits);
   if(stopLoss <= 0)
      return "漂移后的止损位无效";
   if(stopLoss >= ask)
      return "漂移后的止损位必须低于当前买价";

   double distancePoint = (ask - stopLoss) / pricePoint;
   if(distancePoint < stopLossPoint) {
      double tpPrice = 0;
      if(tpPoint > 0)
         tpPrice = NormalizeDouble(ask + tpPoint * pricePoint, digits);
      mJiaoyi.buyWithPrice(mSymbol, Lot, stopLoss, tpPrice, "漂移止损开多单", mInputModel.Magic);
      return "开多单成功";
   }

   double guaPrice = NormalizeDouble(stopLoss + stopLossPoint * pricePoint, digits);
   double tpPrice = 0;
   if(tpPoint > 0)
      tpPrice = NormalizeDouble(guaPrice + tpPoint * pricePoint, digits);
   mJiaoyi.buyguaWithSlPriceAndTpPrice(guaPrice, mSymbol, Lot, stopLoss, tpPrice, "漂移止损挂多单", mInputModel.Magic);
   return "挂多单成功";
}
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/*
 * mSymbol: 交易品种，传空字符串时使用当前图表品种。
 * Lot: 下单手数。
 * Sl: 原始止损位价格。
 * driftPoint: 漂移点数，空单时止损位向上移动。
 * stopLossPoint: 目标止损点数，用于判断市价开空或计算挂空价。
 * tpPoint: 止盈点数，0 表示不设置止盈。
 */
string ApiHelper::SellWithDriftStopLoss(string mSymbol, double Lot, double Sl, double driftPoint, double stopLossPoint, double tpPoint) {
   if(mSymbol == "")
      mSymbol = Symbol();

   if(Lot <= 0)
      return "Lot必须大于0";
   if(Sl <= 0)
      return "止损位必须大于0";
   if(driftPoint < 0)
      return "漂移点数不能小于0";
   if(stopLossPoint <= 0)
      return "止损点数必须大于0";

   double pricePoint = SymbolInfoDouble(mSymbol, SYMBOL_POINT) * mInputModel.Rate;
   if(pricePoint <= 0)
      return "点值无效";

   int digits = (int)SymbolInfoInteger(mSymbol, SYMBOL_DIGITS);
   double bid = SymbolInfoDouble(mSymbol, SYMBOL_BID);
   double stopLoss = NormalizeDouble(Sl + driftPoint * pricePoint, digits);
   if(stopLoss <= bid)
      return "漂移后的止损位必须高于当前卖价";

   double distancePoint = (stopLoss - bid) / pricePoint;
   if(distancePoint < stopLossPoint) {
      double tpPrice = 0;
      if(tpPoint > 0)
         tpPrice = NormalizeDouble(bid - tpPoint * pricePoint, digits);
      mJiaoyi.sellWithPrice(mSymbol, Lot, stopLoss, tpPrice, "漂移止损开空单", mInputModel.Magic);
      return "开空单成功";
   }

   double guaPrice = NormalizeDouble(stopLoss - stopLossPoint * pricePoint, digits);
   double tpPrice = 0;
   if(tpPoint > 0)
      tpPrice = NormalizeDouble(guaPrice - tpPoint * pricePoint, digits);
   mJiaoyi.sellguaWithSlPriceAndTpPrice(guaPrice, mSymbol, Lot, stopLoss, tpPrice, "漂移止损挂空单", mInputModel.Magic);
   return "挂空单成功";
}
