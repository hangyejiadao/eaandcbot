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
#include "../Include/json.mqh"
#include "../Include/CCandlePattern.mqh"
#include "../Include/jiaoyi.mqh"
#include "../Include/InputModel.mqh"
#include "../Include/Model/GuaModel.mqh"
#include "./BtnEnum.mqh"
#include <Arrays/ArrayInt.mqh>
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
   /// @brief 当前均线句柄组对应的交易品种。
   string            mMaHandleSymbol;
   /// @brief 四个分析周期的均线关系短周期句柄，索引依次为 M30、H1、H4、D1。
   int               mMaCrossShortHandles[4];
   /// @brief 四个分析周期的均线关系长周期句柄，索引依次为 M30、H1、H4、D1。
   int               mMaCrossLongHandles[4];
   /// @brief 四个分析周期的均线排列短周期句柄，索引依次为 M30、H1、H4、D1。
   int               mMaArrangeShortHandles[4];
   /// @brief 四个分析周期的均线排列中周期句柄，索引依次为 M30、H1、H4、D1。
   int               mMaArrangeMiddleHandles[4];
   /// @brief 四个分析周期的均线排列长周期句柄，索引依次为 M30、H1、H4、D1。
   int               mMaArrangeLongHandles[4];
   /// @brief 四个分析周期的 RSI 指标句柄，索引依次为 M30、H1、H4、D1。
   int               mRsiHandles[4];
   /// @brief 四个分析周期的 MACD 指标句柄，索引依次为 M30、H1、H4、D1。
   int               mMacdHandles[4];
   /// @brief 四个分析周期的 Wilder ADX 指标句柄，索引依次为 M30、H1、H4、D1。
   int               mAdxWilderHandles[4];
   /// @brief Wilder ADX 计算周期，单位为 K 线根数。
   int               mAdxWilderPeriod;
   /// @brief 按固定索引返回行情分析使用的周期。
   /// @param index 周期索引，0=M30、1=H1、2=H4、3=D1。
   /// @return 对应的 MQL5 周期枚举；索引无效时返回 PERIOD_CURRENT。
   ENUM_TIMEFRAMES   GetAnalysisTimeframe(int index);
   /// @brief 创建一个均线指标句柄并记录创建失败上下文。
   /// @param handle 输出均线指标句柄。
   /// @param symbol 交易品种。
   /// @param timeframe 指标周期。
   /// @param maPeriod 均线计算周期，单位为 K 线根数。
   /// @param maShift 均线绘图偏移，单位为 K 线根数。
   /// @param maMethod 均线计算方法。
   /// @param appliedPrice 均线应用价格。
   /// @return 句柄创建成功时返回 true。
   bool              TryCreateMaHandle(int &handle, string symbol, ENUM_TIMEFRAMES timeframe, int maPeriod, int maShift, ENUM_MA_METHOD maMethod, ENUM_APPLIED_PRICE appliedPrice);
   /// @brief 确保当前交易品种的四周期行情分析指标句柄均已创建。
   /// @param symbol 交易品种。
   /// @return 全部句柄有效时返回 true，否则释放已创建句柄并返回 false。
   bool              EnsureMaHandles(string symbol);
   /// @brief 从持久均线句柄读取最近一根已收盘 K 线的缓冲区 0 数值。
   /// @param value 输出均线价格。
   /// @param handle 已创建的均线指标句柄。
   /// @param symbol 交易品种。
   /// @param timeframe 指标周期。
   /// @param maPeriod 均线计算周期，单位为 K 线根数。
   /// @param maShift 均线相对价格图表的水平偏移，单位为 K 线根数。
   /// @return 历史同步、计算完成且数值有效时返回 true。
   bool              TryCopyClosedMaValue(double &value, int handle, string symbol, ENUM_TIMEFRAMES timeframe, int maPeriod, int maShift);
   /// @brief 判断指定周期历史已同步且至少具备所需 K 线数量。
   /// @param symbol 交易品种。
   /// @param timeframe 指标周期。
   /// @param requiredBars 所需最少历史数量，单位为 K 线根数。
   /// @return 历史已同步且数量充足时返回 true；未就绪时立即返回 false。
   bool              IsSeriesReady(string symbol, ENUM_TIMEFRAMES timeframe, int requiredBars);
   /// @brief 从持久 RSI 句柄读取最近一根已收盘 K 线的缓冲区 0 数值。
   /// @param value 输出 RSI 数值。
   /// @param handle 已创建的 RSI 指标句柄。
   /// @param symbol 交易品种。
   /// @param timeframe 指标周期。
   /// @return 历史和指标均已就绪且完整读取一个有效值时返回 true。
   bool              TryCopyClosedRsiValue(double &value, int handle, string symbol, ENUM_TIMEFRAMES timeframe);
   /// @brief 从持久 MACD 句柄读取最近一根已收盘 K 线的主线和信号线。
   /// @param mainValue 输出缓冲区 0=MAIN_LINE 的数值。
   /// @param signalValue 输出缓冲区 1=SIGNAL_LINE 的数值。
   /// @param handle 已创建的 MACD 指标句柄。
   /// @param symbol 交易品种。
   /// @param timeframe 指标周期。
   /// @return 历史和指标均已就绪且两个缓冲区均完整读取时返回 true。
   bool              TryCopyClosedMacdValues(double &mainValue, double &signalValue, int handle, string symbol, ENUM_TIMEFRAMES timeframe);
   /// @brief 从持久 Wilder ADX 句柄读取最近一根已收盘 K 线的趋势强度和方向线。
   /// @param adxValue 输出缓冲区 0=ADX 的趋势强度值。
   /// @param plusDiValue 输出缓冲区 1=+DI 的正向指标值。
   /// @param minusDiValue 输出缓冲区 2=-DI 的负向指标值。
   /// @param handle 已创建的 Wilder ADX 指标句柄。
   /// @param symbol 交易品种。
   /// @param timeframe 指标周期。
   /// @return 历史和指标均已就绪且三个缓冲区完整读取有效值时返回 true。
   bool              TryCopyClosedAdxWilderValues(double &adxValue, double &plusDiValue, double &minusDiValue, int handle, string symbol, ENUM_TIMEFRAMES timeframe);
   /// @brief 读取上一根已收盘 K 线并计算经典枢轴点的三级支撑和阻力。
   /// @param value 输出按 R3、R2、R1、P、S1、S2、S3 排列的价格文本。
   /// @param symbol 交易品种。
   /// @param timeframe 枢轴点所属周期。
   /// @return 完整读取 shift=1 的 OHLC 且全部枢轴价格有效时返回 true。
   bool              TryGetClassicPivotLevels(string &value, string symbol, ENUM_TIMEFRAMES timeframe);
   /// @brief 将单个周期的均线结果写入接口数据结构。
   /// @param data 待写入的指标数据。
   /// @param index 周期索引，0=M30、1=H1、2=H4、3=D1。
   /// @param value 页面显示文本。
   /// @param bull 多空方向文本：true=多、false=空、NULL=中性或不可用。
   void              SetTimeframeResult(IndicatorData &data, int index, string value, string bull);
   /// @brief 读取最近已收盘 K 线的开盘时间，用作同周期快照标识。
   /// @param barTime 输出最近已收盘 K 线的开盘时间。
   /// @param symbol 交易品种。
   /// @param timeframe 指标周期。
   /// @return 时间序列已就绪且时间有效时返回 true。
   bool              TryGetClosedBarTime(datetime &barTime, string symbol, ENUM_TIMEFRAMES timeframe);
   /// @brief 判断错误码是否表示历史或指标数据仍在正常加载。
   /// @param errorCode GetLastError 返回的 MQL5 运行时错误码。
   /// @return 数据尚未准备完成或没有错误时返回 true。
   bool              IsExpectedMaDataError(int errorCode);
   /// @brief 释放单个均线指标句柄，并在失败后立即记录错误码。
   /// @param handle 待释放的句柄；无论成功失败，调用后一律置为 INVALID_HANDLE，避免重复释放失效句柄。
   /// @return 句柄已经无效、成功释放或已被终端释放（错误码 4807）时返回 true；其他失败时记录错误并返回 false。
   bool              ReleaseMaHandle(int &handle);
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
   /// @brief 创建 API 助手并将全部行情分析指标句柄初始化为无效状态。
   /// @param magic EA 用于识别自有交易的魔术号。
   ApiHelper(int magic);
   /// @brief 析构 API 助手并释放仍然有效的行情分析指标句柄。
   ~ApiHelper();
   /// @brief 为指定交易品种创建行情分析所需的均线、RSI、MACD 和 Wilder ADX 指标句柄。
   /// @param symbol 交易品种。
   /// @return 全部四周期句柄创建成功时返回 true；任一失败时释放已创建资源并返回 false。
   bool              InitializeMaHandles(string symbol);
   /// @brief 释放全部行情分析指标句柄，并在全部成功后清除对应交易品种。
   /// @return 全部句柄已经无效或成功释放时返回 true。
   bool              ReleaseMaHandles();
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
   /// @note 更新前会释放旧均线句柄，后续读取会按新参数受控重建。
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
   /// @return 短均线高于长均线为多、低于长均线为空、重合为中性；数据不足时标记为不可用。
   IndicatorData     getMaCross(string symbol);
   /// @brief 统计指定品种四个周期最近已收盘 K 线的短、中、长期均线排列方向。
   /// @param symbol 要分析的交易品种。
   /// @return 多头排列、空头排列、排列不明或数据不可用的指标数据。
   IndicatorData     getMaArrage(string symbol);
   /// @brief 识别指定品种四个周期的 K 线形态及其多空方向。
   /// @param symbol 要分析的交易品种。
   /// @return M30、H1、H4、D1 的形态识别结果。
   IndicatorData     getCandlePattern(string symbol);
   /// @brief 计算指定品种四个周期的经典枢轴支撑位、中心位和阻力位。
   /// @param symbol 要分析的交易品种。
   /// @return 各周期上一根已收盘 K 线推导的 R3 至 S3 价格；数据不足时标记为不可用。
   IndicatorData     getPivotPoints(string symbol);
   /// @brief 统计指定品种四个周期的 14 周期 Wilder ADX 趋势强度和方向。
   /// @param symbol 要分析的交易品种。
   /// @return ADX 强度及 +DI/-DI 方向；数据不足时标记为不可用。
   IndicatorData     getAdxWilder(string symbol);
   CCandlePattern    mCCandlePattern;
   /// @brief 按当前图表品种及模型参数提交自定义买入挂单。
   /// @param m 挂单模型，包含价格、手数和止损止盈换算点数。
   /// @note 换算后的止损止盈点数沿用向零截断到 int 的规则；提交结果由交易帮助器处理。
   void              BuyGua(GuaModelEntity &m);
   /// @brief 按当前图表品种及模型参数提交自定义卖出挂单。
   /// @param m 挂单模型，包含价格、手数和止损止盈换算点数。
   /// @note 换算后的止损止盈点数沿用向零截断到 int 的规则；提交结果由交易帮助器处理。
   void              SellGua(GuaModelEntity &m);

   string            jsonbool(string t);

   /// @brief 读取交易服务器时区当天的财经日历事件并序列化为 JSON 返回。
   /// @return 包含 success、error 和 events 数组的 JSON 字符串。
   string            GetTodayEconomicCalendar();
   /// @brief 按请求参数读取指定品种与周期的 K 线并序列化为 JSON 数组返回（供网站图表经 WebSocket 通道直读）。
   /// @param txt 完整请求文本，形如 /api/GetChartHistory?Symbol=XAUUSD&Period=H1&Count=300&StartPos=0（StartPos 可选，从最新一根往回数的起始位置，图表向左翻页取更早历史时用）。
   /// @return 按时间升序的 K 线 JSON 数组（time 为 UTC 的 Unix 秒）；参数无效或无数据时返回带 Error 字段的 JSON 对象。
   string            GetChartHistory(string txt);
   /// @brief 按事件单位和倍数将数值格式化为带后缀的显示文本。
   /// @param value 预测或前值的原始数值。
   /// @param event 事件元数据，用于读取单位和倍数。
   /// @return 格式化后的文本，如 "3.2%" 或 "214K"。
   string            FormatCalendarValue(double value, MqlCalendarEvent &event);
   /// @brief 将事件重要性枚举转换为前端展示用的英文文本。
   /// @param importance 财经日历事件重要性枚举。
   /// @return High、Medium 或 Low。
   string            CalendarImportanceText(ENUM_CALENDAR_EVENT_IMPORTANCE importance);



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

   /// @brief 按漂移规则开多：止损位先按漂移点数下移，止损距离小于目标止损点数时市价开多，否则在目标止损位挂多单。
   /// @param mSymbol 交易品种，传空字符串时使用当前图表品种。
   /// @param Lot 下单手数，单位为手。
   /// @param Sl 原始止损位价格，单位为价格。
   /// @param driftPoint 漂移点数，多单时止损位向下移动，单位为点。
   /// @param stopLossPoint 目标止损点数，用于判断市价开多或计算挂多价，单位为点。
   /// @param tpPoint 止盈点数，0 表示不设置止盈，单位为点。
   /// @return 成功时返回附截图路径的开多单或挂多单成功文本；参数无效或发送失败时返回失败原因文本，发送失败含服务器返回码。
   string            BuyWithDriftStopLoss(string mSymbol, double Lot, double Sl, double driftPoint, double stopLossPoint, double tpPoint);

   /// @brief 按漂移规则开空：止损位先按漂移点数上移，止损距离小于目标止损点数时市价开空，否则在目标止损位挂空单。
   /// @param mSymbol 交易品种，传空字符串时使用当前图表品种。
   /// @param Lot 下单手数，单位为手。
   /// @param Sl 原始止损位价格，单位为价格。
   /// @param driftPoint 漂移点数，空单时止损位向上移动，单位为点。
   /// @param stopLossPoint 目标止损点数，用于判断市价开空或计算挂空价，单位为点。
   /// @param tpPoint 止盈点数，0 表示不设置止盈，单位为点。
   /// @return 成功时返回附截图路径的开空单或挂空单成功文本；参数无效或发送失败时返回失败原因文本，发送失败含服务器返回码。
   string            SellWithDriftStopLoss(string mSymbol, double Lot, double Sl, double driftPoint, double stopLossPoint, double tpPoint);


private:
   /// @brief 截取指定品种的 H1、H4 和 D1 K 线图。
   /// @param symbol 要截取的交易品种；为空时使用当前图表品种。
   /// @return 以 ScreenshotH1、ScreenshotH4、ScreenshotD1 键值返回的本地文件路径文本。
   string            CaptureOrderCharts(string symbol);
   /// @brief 将订单截图路径追加到接口响应中。
   /// @param response 原始订单处理结果。
   /// @param symbol 截图对应的交易品种。
   /// @return 追加截图路径后的接口响应。
   string            AppendOrderChartScreenshots(string response, string symbol);
   /// @brief 按操作名称和交易服务器返回码生成下单失败回传文本。
   /// @param actionText 操作名称，取值为开多单、开空单、挂多单或挂空单。
   /// @param retcode 交易服务器返回码（MqlTradeResult.retcode）。
   /// @return 形如“开多单失败：无效止损（retcode=10016）”的文本；未收录的返回码原因记为未知错误，原文返回码始终保留在文本末尾。
   string            OrderFailureText(string actionText, uint retcode);
   /// @brief 将交易品种转换成安全的文件名片段。
   /// @param symbol 原始交易品种。
   /// @return 可用于截图文件名的品种文本。
   string            SanitizeChartFilePart(string symbol);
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
/// @brief 读取交易服务器时区当天的财经日历事件并序列化为 JSON 返回。
/// @return 包含 success、error 和 events 数组的 JSON 字符串；查询失败时 success 为 false。
string ApiHelper::GetTodayEconomicCalendar(void) {
   CJAVal response(NULL, jtOBJ);
   CJAVal items(NULL, jtARRAY);
   MqlCalendarValue values[];

   datetime server_now = TimeTradeServer();
   datetime day_from = StringToTime(TimeToString(server_now, TIME_DATE));
   datetime day_to = day_from + 24 * 60 * 60 - 1;

   ResetLastError();
   int count = CalendarValueHistory(values, day_from, day_to);
   if(count < 0) {
      int error_code = GetLastError();
      response["success"] = false;
      response["error"] = StringFormat("CalendarValueHistory failed: %d", error_code);
      response["events"].Set(items);
      return response.Serialize();
   }

   for(int i = 0; i < count; i++) {
      MqlCalendarEvent calendar_event;
      MqlCalendarCountry country;
      if(!CalendarEventById(values[i].event_id, calendar_event))
         continue;
      if(!CalendarCountryById(calendar_event.country_id, country))
         continue;

      MqlDateTime event_time;
      TimeToStruct(values[i].time, event_time);
      string iso_time = StringFormat("%04d-%02d-%02dT%02d:%02d:%02d",
                                     event_time.year, event_time.mon, event_time.day,
                                     event_time.hour, event_time.min, event_time.sec);

      CJAVal item(NULL, jtOBJ);
      item["title"] = calendar_event.name;
      item["country"] = country.currency;
      item["date"] = iso_time;
      item["localTime"] = StringFormat("%02d:%02d", event_time.hour, event_time.min);
      item["impact"] = CalendarImportanceText(calendar_event.importance);
      item["forecast"] = values[i].HasForecastValue()
                         ? FormatCalendarValue(values[i].GetForecastValue(), calendar_event)
                         : "";
      item["previous"] = values[i].HasPreviousValue()
                         ? FormatCalendarValue(values[i].GetPreviousValue(), calendar_event)
                         : "";
      items.Add(item);
   }

   response["success"] = true;
   response["error"] = "";
   response["events"].Set(items);
   return response.Serialize();
}

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 按请求参数读取指定品种与周期的 K 线并序列化为 JSON 数组返回。
/// @param txt 完整请求文本，形如 /api/GetChartHistory?Symbol=XAUUSD&Period=H1&Count=300&StartPos=0（StartPos 可选，从最新一根往回数的起始位置，图表向左翻页取更早历史时用）。
/// @return 按时间升序的 K 线 JSON 数组（time 为 UTC 的 Unix 秒，含正在形成中的最新一根）；参数无效或无数据时返回带 Error 字段的 JSON 对象。
string ApiHelper::GetChartHistory(string txt) {
   int pos = StringFind(txt, "?");
   if(pos < 0)
      return "{\"Error\":\"BadRequest\"}";

   string query = StringSubstr(txt, pos + 1);
   string params[];
   int paramCount = StringSplit(query, '&', params);

   string symbol = Symbol();
   string periodText = "H1";
   int count = 300;
   int startPos = 0;
   for(int i = 0; i < paramCount; i++) {
      string kv[];
      int n = StringSplit(params[i], '=', kv);
      if(n != 2)
         continue;
      if(kv[0] == "Symbol" && kv[1] != "")
         symbol = kv[1];
      if(kv[0] == "Period" && kv[1] != "")
         periodText = kv[1];
      if(kv[0] == "Count")
         count = (int)StringToInteger(kv[1]);
      if(kv[0] == "StartPos")
         startPos = (int)StringToInteger(kv[1]);
   }

   if(symbol == "" || !SymbolSelect(symbol, true))
      return "{\"Error\":\"SymbolUnavailable\"}";

   ENUM_TIMEFRAMES period = PERIOD_H1;
   if(periodText == "M1")
      period = PERIOD_M1;
   else if(periodText == "M5")
      period = PERIOD_M5;
   else if(periodText == "M15")
      period = PERIOD_M15;
   else if(periodText == "M30")
      period = PERIOD_M30;
   else if(periodText == "H1")
      period = PERIOD_H1;
   else if(periodText == "H4")
      period = PERIOD_H4;
   else if(periodText == "D1")
      period = PERIOD_D1;
   else
      return "{\"Error\":\"PeriodUnsupported\"}";

   if(count < 10)
      count = 10;
   if(count > 1000)
      count = 1000;
   if(startPos < 0)
      startPos = 0;

   MqlRates rates[];
   int copied = CopyRates(symbol, period, startPos, count, rates);
   if(copied <= 0)
      return "{\"Error\":\"NoData\"}";

   int digits = (int)SymbolInfoInteger(symbol, SYMBOL_DIGITS);
   bool ascending = copied == 1 || rates[0].time <= rates[copied - 1].time;
   string json = "[";
   for(int k = 0; k < copied; k++) {
      int i = ascending ? k : copied - 1 - k;
      if(k > 0)
         json += ",";
      // K 线时间是 MT5 服务器时间（UTC+3），换算为 UTC 的 Unix 秒与网站图表接口保持一致。
      long utcTime = (long)rates[i].time - 3 * 3600;
      json += "{\"time\":" + IntegerToString(utcTime)
            + ",\"open\":" + DoubleToString(rates[i].open, digits)
            + ",\"high\":" + DoubleToString(rates[i].high, digits)
            + ",\"low\":" + DoubleToString(rates[i].low, digits)
            + ",\"close\":" + DoubleToString(rates[i].close, digits)
            + ",\"volume\":" + IntegerToString(rates[i].tick_volume)
            + "}";
   }
   json += "]";
   return json;
}

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 按事件单位和倍数将数值格式化为带后缀的显示文本。
/// @param value 预测或前值的原始数值。
/// @param event 事件元数据，用于读取单位和倍数。
/// @return 格式化后的文本，如 "3.2%" 或 "214K"。
string ApiHelper::FormatCalendarValue(double value, MqlCalendarEvent &event) {   string suffix = "";
   if(event.unit == CALENDAR_UNIT_PERCENT)
      suffix = "%";

   if(event.multiplier == CALENDAR_MULTIPLIER_THOUSANDS)
      suffix += "K";
   else if(event.multiplier == CALENDAR_MULTIPLIER_MILLIONS)
      suffix += "M";
   else if(event.multiplier == CALENDAR_MULTIPLIER_BILLIONS)
      suffix += "B";
   else if(event.multiplier == CALENDAR_MULTIPLIER_TRILLIONS)
      suffix += "T";

   return DoubleToString(value, (int)event.digits) + suffix;
}

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 将事件重要性枚举转换为前端展示用的英文文本。
/// @param importance 财经日历事件重要性枚举。
/// @return High、Medium 或 Low。
string ApiHelper::CalendarImportanceText(ENUM_CALENDAR_EVENT_IMPORTANCE importance) {
   if(importance == CALENDAR_IMPORTANCE_HIGH)
      return "High";
   if(importance == CALENDAR_IMPORTANCE_MODERATE)
      return "Medium";
   return "Low";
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
/// @brief 统计指定品种四个周期最近已收盘 K 线的短、中、长期均线排列方向。
/// @param symbol 要分析的交易品种。
/// @return 多头排列、空头排列、排列不明或数据不可用的指标数据。
IndicatorData ApiHelper::getMaArrage(string symbol) {
   IndicatorData mData;
   mData.Label = "均线排列";
   if(!EnsureMaHandles(symbol)) {
      for(int i = 0; i < 4; i++)
         SetTimeframeResult(mData, i, "数据不可用", "NULL");
      return mData;
   }

   for(int i = 0; i < 4; i++) {
      ENUM_TIMEFRAMES timeframe = GetAnalysisTimeframe(i);
      double shortValue = EMPTY_VALUE;
      double middleValue = EMPTY_VALUE;
      double longValue = EMPTY_VALUE;
      datetime barTimeBefore = 0;
      bool barTimeReady = TryGetClosedBarTime(barTimeBefore, symbol, timeframe);
      bool shortReady = TryCopyClosedMaValue(shortValue, mMaArrangeShortHandles[i], symbol, timeframe, mIndicatorInput.ShortMaArrage, mIndicatorInput.maArrageShift);
      bool middleReady = TryCopyClosedMaValue(middleValue, mMaArrangeMiddleHandles[i], symbol, timeframe, mIndicatorInput.MiddleMaArrage, mIndicatorInput.maArrageShift);
      bool longReady = TryCopyClosedMaValue(longValue, mMaArrangeLongHandles[i], symbol, timeframe, mIndicatorInput.LongMaArrage, mIndicatorInput.maArrageShift);
      datetime barTimeAfter = 0;
      bool sameBar = TryGetClosedBarTime(barTimeAfter, symbol, timeframe) && barTimeReady && barTimeBefore == barTimeAfter;
      if(!sameBar || !shortReady || !middleReady || !longReady) {
         SetTimeframeResult(mData, i, "数据不可用", "NULL");
      } else if(shortValue > middleValue && middleValue > longValue) {
         SetTimeframeResult(mData, i, "均线多头排列", "true");
      } else if(shortValue < middleValue && middleValue < longValue) {
         SetTimeframeResult(mData, i, "均线空头排列", "false");
      } else {
         SetTimeframeResult(mData, i, "均线排列不明", "NULL");
      }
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
   for(int i = 0; i < ArraySize(times); i++) {
      ENUM_TIMEFRAMES time = times[i];
      if(!IsSeriesReady(symbol, time, 15)) {
         SetTimeframeResult(mData, i, "数据不可用", "NULL");
         continue;
      }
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


/// @brief 按固定索引返回行情分析使用的周期。
/// @param index 周期索引，0=M30、1=H1、2=H4、3=D1。
/// @return 对应的 MQL5 周期枚举；索引无效时返回 PERIOD_CURRENT。
ENUM_TIMEFRAMES ApiHelper::GetAnalysisTimeframe(int index) {
   switch(index) {
      case 0:
         return PERIOD_M30;
      case 1:
         return PERIOD_H1;
      case 2:
         return PERIOD_H4;
      case 3:
         return PERIOD_D1;
   }
   return PERIOD_CURRENT;
}

/// @brief 创建一个均线指标句柄并记录创建失败上下文。
/// @param handle 输出均线指标句柄。
/// @param symbol 交易品种。
/// @param timeframe 指标周期。
/// @param maPeriod 均线计算周期，单位为 K 线根数。
/// @param maShift 均线绘图偏移，单位为 K 线根数。
/// @param maMethod 均线计算方法。
/// @param appliedPrice 均线应用价格。
/// @return 句柄创建成功时返回 true。
bool ApiHelper::TryCreateMaHandle(int &handle, string symbol, ENUM_TIMEFRAMES timeframe, int maPeriod, int maShift, ENUM_MA_METHOD maMethod, ENUM_APPLIED_PRICE appliedPrice) {
   handle = INVALID_HANDLE;
   if(StringLen(symbol) == 0 || maPeriod <= 0)
      return false;

   ResetLastError();
   handle = iMA(symbol, timeframe, maPeriod, maShift, maMethod, appliedPrice);
   if(handle == INVALID_HANDLE) {
      int errorCode = GetLastError();
      PrintFormat("创建均线句柄失败，品种=%s，周期=%s，均线周期=%d，错误码=%d", symbol, EnumToString(timeframe), maPeriod, errorCode);
      return false;
   }
   return true;
}

/// @brief 为指定交易品种创建行情分析所需的均线、RSI、MACD 和 Wilder ADX 指标句柄。
/// @param symbol 交易品种。
/// @return 全部四周期句柄创建成功时返回 true；任一失败时释放已创建资源并返回 false。
bool ApiHelper::InitializeMaHandles(string symbol) {
   if(!ReleaseMaHandles())
      return false;
   if(StringLen(symbol) == 0 || mIndicatorInput.rsiPeriod <= 0 || mIndicatorInput.MacdFast <= 0 ||
      mIndicatorInput.MacdSlow <= 0 || mIndicatorInput.MacdSignal <= 0 ||
      mIndicatorInput.ShortMaArrage <= 0 || mIndicatorInput.MiddleMaArrage <= 0 || mIndicatorInput.LongMaArrage <= 0 ||
      mIndicatorInput.ShortMaCross <= 0 || mIndicatorInput.LongMaCross <= 0 ||
      mIndicatorInput.MacdFast >= mIndicatorInput.MacdSlow ||
      mIndicatorInput.ShortMaCross >= mIndicatorInput.LongMaCross ||
      mIndicatorInput.ShortMaArrage >= mIndicatorInput.MiddleMaArrage ||
      mIndicatorInput.MiddleMaArrage >= mIndicatorInput.LongMaArrage) {
      PrintFormat("均线参数无效，品种=%s，关系周期=%d/%d，排列周期=%d/%d/%d", symbol,
                  mIndicatorInput.ShortMaCross, mIndicatorInput.LongMaCross, mIndicatorInput.ShortMaArrage,
                  mIndicatorInput.MiddleMaArrage, mIndicatorInput.LongMaArrage);
      return false;
   }

   ResetLastError();
   if(!SymbolSelect(symbol, true)) {
      int errorCode = GetLastError();
      PrintFormat("选择均线分析品种失败，品种=%s，错误码=%d", symbol, errorCode);
      return false;
   }

   for(int i = 0; i < 4; i++) {
      ENUM_TIMEFRAMES timeframe = GetAnalysisTimeframe(i);
      bool created = TryCreateMaHandle(mMaCrossShortHandles[i], symbol, timeframe, mIndicatorInput.ShortMaCross,
                                       mIndicatorInput.maCrossShift, mIndicatorInput.maCrossMethod, mIndicatorInput.maCrossApply) &&
                     TryCreateMaHandle(mMaCrossLongHandles[i], symbol, timeframe, mIndicatorInput.LongMaCross,
                                       mIndicatorInput.maCrossShift, mIndicatorInput.maCrossMethod, mIndicatorInput.maCrossApply) &&
                     TryCreateMaHandle(mMaArrangeShortHandles[i], symbol, timeframe, mIndicatorInput.ShortMaArrage,
                                       mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice) &&
                     TryCreateMaHandle(mMaArrangeMiddleHandles[i], symbol, timeframe, mIndicatorInput.MiddleMaArrage,
                                       mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice) &&
                     TryCreateMaHandle(mMaArrangeLongHandles[i], symbol, timeframe, mIndicatorInput.LongMaArrage,
                                       mIndicatorInput.maArrageShift, mIndicatorInput.maArrageMethod, mIndicatorInput.maArrageApplyPrice);
      if(created) {
         ResetLastError();
         mRsiHandles[i] = iRSI(symbol, timeframe, mIndicatorInput.rsiPeriod, mIndicatorInput.rsiAppliedPrice);
         created = mRsiHandles[i] != INVALID_HANDLE;
      }
      if(created) {
         ResetLastError();
         mMacdHandles[i] = iMACD(symbol, timeframe, mIndicatorInput.MacdFast, mIndicatorInput.MacdSlow,
                                  mIndicatorInput.MacdSignal, mIndicatorInput.macdApplyPrice);
         created = mMacdHandles[i] != INVALID_HANDLE;
      }
      if(created) {
         ResetLastError();
         mAdxWilderHandles[i] = iADXWilder(symbol, timeframe, mAdxWilderPeriod);
         created = mAdxWilderHandles[i] != INVALID_HANDLE;
      }
      if(!created) {
         int errorCode = GetLastError();
         PrintFormat("创建行情指标句柄失败，品种=%s，周期=%s，错误码=%d", symbol, EnumToString(timeframe), errorCode);
         ReleaseMaHandles();
         return false;
      }
   }

   mMaHandleSymbol = symbol;
   return true;
}

/// @brief 确保当前交易品种的四周期行情分析指标句柄均已创建。
/// @param symbol 交易品种。
/// @return 全部句柄有效时返回 true，否则释放旧句柄后尝试重新创建。
bool ApiHelper::EnsureMaHandles(string symbol) {
   if(symbol == mMaHandleSymbol) {
      bool allValid = true;
      for(int i = 0; i < 4; i++) {
         if(mMaCrossShortHandles[i] == INVALID_HANDLE || mMaCrossLongHandles[i] == INVALID_HANDLE ||
            mMaArrangeShortHandles[i] == INVALID_HANDLE || mMaArrangeMiddleHandles[i] == INVALID_HANDLE ||
            mMaArrangeLongHandles[i] == INVALID_HANDLE || mRsiHandles[i] == INVALID_HANDLE ||
            mMacdHandles[i] == INVALID_HANDLE || mAdxWilderHandles[i] == INVALID_HANDLE) {
            allValid = false;
            break;
         }
      }
      if(allValid)
         return true;
   }
   return InitializeMaHandles(symbol);
}

/// @brief 从持久均线句柄读取最近一根已收盘 K 线的缓冲区 0 数值。
/// @param value 输出均线价格。
/// @param handle 已创建的均线指标句柄。
/// @param symbol 交易品种。
/// @param timeframe 指标周期。
/// @param maPeriod 均线计算周期，单位为 K 线根数。
/// @param maShift 均线相对价格图表的水平偏移，单位为 K 线根数。
/// @return 历史同步、计算完成且数值有效时返回 true。
bool ApiHelper::TryCopyClosedMaValue(double &value, int handle, string symbol, ENUM_TIMEFRAMES timeframe, int maPeriod, int maShift) {
   value = EMPTY_VALUE;
   if(handle == INVALID_HANDLE || maPeriod <= 0)
      return false;

   long synchronized = 0;
   ResetLastError();
   if(!SeriesInfoInteger(symbol, timeframe, SERIES_SYNCHRONIZED, synchronized)) {
      int errorCode = GetLastError();
      if(!IsExpectedMaDataError(errorCode))
         PrintFormat("读取 K 线同步状态失败，品种=%s，周期=%s，均线周期=%d，错误码=%d", symbol, EnumToString(timeframe), maPeriod, errorCode);
      return false;
   }
   if(synchronized == 0)
      return false;

   long startPositionValue = 1 - (long)maShift;
   long historicalShiftValue = startPositionValue > 1 ? startPositionValue : 1;
   long requiredBarsValue = (long)maPeriod + historicalShiftValue;
   if(startPositionValue < -2147483648 || startPositionValue > 2147483647 || requiredBarsValue > 2147483647) {
      PrintFormat("均线读取位置超出 int 范围，品种=%s，周期=%s，均线周期=%d，偏移=%d", symbol, EnumToString(timeframe), maPeriod, maShift);
      return false;
   }
   int startPosition = (int)startPositionValue;
   int requiredBars = (int)requiredBarsValue;

   ResetLastError();
   int availableBars = Bars(symbol, timeframe);
   int barsError = GetLastError();
   if(availableBars <= 0) {
      if(!IsExpectedMaDataError(barsError))
         PrintFormat("读取 K 线数量失败，品种=%s，周期=%s，请求=%d，实际=%d，错误码=%d", symbol, EnumToString(timeframe), requiredBars, availableBars, barsError);
      return false;
   }

   ResetLastError();
   int calculatedBars = BarsCalculated(handle);
   if(calculatedBars < 0) {
      int errorCode = GetLastError();
      if(!IsExpectedMaDataError(errorCode))
         PrintFormat("读取均线已计算数量失败，品种=%s，周期=%s，均线周期=%d，请求=%d，实际=%d，句柄=%d，错误码=%d",
                     symbol, EnumToString(timeframe), maPeriod, requiredBars, calculatedBars, handle, errorCode);
      return false;
   }
   if(availableBars < requiredBars || calculatedBars < requiredBars)
      return false;

   double values[];
   ArraySetAsSeries(values, true);
   ResetLastError();
   int copied = CopyBuffer(handle, 0, startPosition, 1, values);
   int copyError = GetLastError();
   if(copied < 0) {
      if(!IsExpectedMaDataError(copyError))
         PrintFormat("复制均线缓冲区失败，品种=%s，周期=%s，均线周期=%d，请求=1，实际=%d，起始位置=%d，句柄=%d，错误码=%d",
                     symbol, EnumToString(timeframe), maPeriod, copied, startPosition, handle, copyError);
      return false;
   }
   if(copied != 1 || ArraySize(values) < 1 || values[0] == EMPTY_VALUE || !MathIsValidNumber(values[0]))
      return false;

   value = values[0];
   return true;
}

/// @brief 判断指定周期历史已同步且至少具备所需 K 线数量。
/// @param symbol 交易品种。
/// @param timeframe 指标周期。
/// @param requiredBars 所需最少历史数量，单位为 K 线根数。
/// @return 历史已同步且数量充足时返回 true；未就绪时立即返回 false。
bool ApiHelper::IsSeriesReady(string symbol, ENUM_TIMEFRAMES timeframe, int requiredBars) {
   if(StringLen(symbol) == 0 || requiredBars <= 0)
      return false;

   long synchronized = 0;
   ResetLastError();
   if(!SeriesInfoInteger(symbol, timeframe, SERIES_SYNCHRONIZED, synchronized) || synchronized == 0)
      return false;

   ResetLastError();
   int availableBars = Bars(symbol, timeframe);
   return availableBars >= requiredBars;
}

/// @brief 从持久 RSI 句柄读取最近一根已收盘 K 线的缓冲区 0 数值。
/// @param value 输出 RSI 数值。
/// @param handle 已创建的 RSI 指标句柄。
/// @param symbol 交易品种。
/// @param timeframe 指标周期。
/// @return 历史和指标均已就绪且完整读取一个有效值时返回 true。
bool ApiHelper::TryCopyClosedRsiValue(double &value, int handle, string symbol, ENUM_TIMEFRAMES timeframe) {
   value = EMPTY_VALUE;
   int requiredBars = mIndicatorInput.rsiPeriod + 2;
   if(handle == INVALID_HANDLE || !IsSeriesReady(symbol, timeframe, requiredBars))
      return false;

   ResetLastError();
   if(BarsCalculated(handle) < requiredBars)
      return false;

   double values[];
   ArraySetAsSeries(values, true);
   ResetLastError();
   int copied = CopyBuffer(handle, 0, 1, 1, values);
   if(copied != 1 || ArraySize(values) != 1 || values[0] == EMPTY_VALUE || !MathIsValidNumber(values[0]))
      return false;

   value = values[0];
   return true;
}

/// @brief 从持久 MACD 句柄读取最近一根已收盘 K 线的主线和信号线。
/// @param mainValue 输出缓冲区 0=MAIN_LINE 的数值。
/// @param signalValue 输出缓冲区 1=SIGNAL_LINE 的数值。
/// @param handle 已创建的 MACD 指标句柄。
/// @param symbol 交易品种。
/// @param timeframe 指标周期。
/// @return 历史和指标均已就绪且两个缓冲区均完整读取时返回 true。
bool ApiHelper::TryCopyClosedMacdValues(double &mainValue, double &signalValue, int handle, string symbol, ENUM_TIMEFRAMES timeframe) {
   mainValue = EMPTY_VALUE;
   signalValue = EMPTY_VALUE;
   int requiredBars = mIndicatorInput.MacdSlow + mIndicatorInput.MacdSignal + 2;
   if(handle == INVALID_HANDLE || !IsSeriesReady(symbol, timeframe, requiredBars))
      return false;

   ResetLastError();
   if(BarsCalculated(handle) < requiredBars)
      return false;

   double mainValues[];
   double signalValues[];
   ArraySetAsSeries(mainValues, true);
   ArraySetAsSeries(signalValues, true);
   ResetLastError();
   int mainCopied = CopyBuffer(handle, 0, 1, 1, mainValues);
   int signalCopied = CopyBuffer(handle, 1, 1, 1, signalValues);
   if(mainCopied != 1 || signalCopied != 1 || ArraySize(mainValues) != 1 || ArraySize(signalValues) != 1 ||
      mainValues[0] == EMPTY_VALUE || signalValues[0] == EMPTY_VALUE ||
      !MathIsValidNumber(mainValues[0]) || !MathIsValidNumber(signalValues[0]))
      return false;

   mainValue = mainValues[0];
   signalValue = signalValues[0];
   return true;
}

/// @brief 从 0=ADX、1=+DI、2=-DI 缓冲区读取最近一根已收盘 K 线的 Wilder ADX 数据。
/// @param adxValue 输出趋势强度值。
/// @param plusDiValue 输出正向指标值。
/// @param minusDiValue 输出负向指标值。
/// @param handle 已创建的 Wilder ADX 指标句柄。
/// @param symbol 交易品种。
/// @param timeframe 指标周期。
/// @return 三个缓冲区均完整读取一个有效值时返回 true，否则返回 false。
bool ApiHelper::TryCopyClosedAdxWilderValues(double &adxValue, double &plusDiValue, double &minusDiValue, int handle, string symbol, ENUM_TIMEFRAMES timeframe) {
   adxValue = EMPTY_VALUE;
   plusDiValue = EMPTY_VALUE;
   minusDiValue = EMPTY_VALUE;
   if(handle == INVALID_HANDLE || mAdxWilderPeriod <= 0 || !IsSeriesReady(symbol, timeframe, mAdxWilderPeriod + 2))
      return false;

   datetime barTimeBefore = 0;
   if(!TryGetClosedBarTime(barTimeBefore, symbol, timeframe))
      return false;

   ResetLastError();
   if(BarsCalculated(handle) < mAdxWilderPeriod + 2)
      return false;

   double adxValues[];
   double plusDiValues[];
   double minusDiValues[];
   ArraySetAsSeries(adxValues, true);
   ArraySetAsSeries(plusDiValues, true);
   ArraySetAsSeries(minusDiValues, true);
   ResetLastError();
   int adxCopied = CopyBuffer(handle, 0, 1, 1, adxValues);
   int plusDiCopied = CopyBuffer(handle, 1, 1, 1, plusDiValues);
   int minusDiCopied = CopyBuffer(handle, 2, 1, 1, minusDiValues);
   datetime barTimeAfter = 0;
   bool sameBar = TryGetClosedBarTime(barTimeAfter, symbol, timeframe) && barTimeBefore == barTimeAfter;
   if(!sameBar || adxCopied != 1 || plusDiCopied != 1 || minusDiCopied != 1 ||
      ArraySize(adxValues) != 1 || ArraySize(plusDiValues) != 1 || ArraySize(minusDiValues) != 1 ||
      adxValues[0] == EMPTY_VALUE || plusDiValues[0] == EMPTY_VALUE || minusDiValues[0] == EMPTY_VALUE ||
      !MathIsValidNumber(adxValues[0]) || !MathIsValidNumber(plusDiValues[0]) || !MathIsValidNumber(minusDiValues[0]))
      return false;

   adxValue = adxValues[0];
   plusDiValue = plusDiValues[0];
   minusDiValue = minusDiValues[0];
   return true;
}

/// @brief 使用上一根已收盘 K 线的最高价、最低价和收盘价计算经典枢轴点。
/// @param value 输出分号分隔的 R3、R2、R1、P、S1、S2、S3 价格，单位为品种价格。
/// @param symbol 交易品种。
/// @param timeframe 枢轴点所属周期。
/// @return shift=1 的 K 线完整且所有价格有效时返回 true，否则返回 false。
bool ApiHelper::TryGetClassicPivotLevels(string &value, string symbol, ENUM_TIMEFRAMES timeframe) {
   value = "";
   if(!IsSeriesReady(symbol, timeframe, 2))
      return false;

   MqlRates rates[];
   ArraySetAsSeries(rates, true);
   ResetLastError();
   int copied = CopyRates(symbol, timeframe, 1, 1, rates);
   if(copied != 1 || ArraySize(rates) != 1 || rates[0].time <= 0 ||
      !MathIsValidNumber(rates[0].high) || !MathIsValidNumber(rates[0].low) ||
      !MathIsValidNumber(rates[0].close) || rates[0].high < rates[0].low)
      return false;

   datetime barTimeAfter = 0;
   if(!TryGetClosedBarTime(barTimeAfter, symbol, timeframe) || rates[0].time != barTimeAfter)
      return false;

   double high = rates[0].high;
   double low = rates[0].low;
   double close = rates[0].close;
   double pivot = (high + low + close) / 3.0;
   double range = high - low;
   double resistance1 = 2.0 * pivot - low;
   double support1 = 2.0 * pivot - high;
   double resistance2 = pivot + range;
   double support2 = pivot - range;
   double resistance3 = high + 2.0 * (pivot - low);
   double support3 = low - 2.0 * (high - pivot);
   if(!MathIsValidNumber(pivot) || !MathIsValidNumber(resistance1) || !MathIsValidNumber(resistance2) ||
      !MathIsValidNumber(resistance3) || !MathIsValidNumber(support1) || !MathIsValidNumber(support2) ||
      !MathIsValidNumber(support3))
      return false;

   long digitsValue = 0;
   ResetLastError();
   if(!SymbolInfoInteger(symbol, SYMBOL_DIGITS, digitsValue) || digitsValue < 0)
      return false;
   int digits = (int)digitsValue;
   value = "R3=" + DoubleToString(resistance3, digits) +
           ";R2=" + DoubleToString(resistance2, digits) +
           ";R1=" + DoubleToString(resistance1, digits) +
           ";P=" + DoubleToString(pivot, digits) +
           ";S1=" + DoubleToString(support1, digits) +
           ";S2=" + DoubleToString(support2, digits) +
           ";S3=" + DoubleToString(support3, digits);
   return true;
}

/// @brief 将单个周期的均线结果写入接口数据结构。
/// @param data 待写入的指标数据。
/// @param index 周期索引，0=M30、1=H1、2=H4、3=D1。
/// @param value 页面显示文本。
/// @param bull 多空方向文本：true=多、false=空、NULL=中性或不可用。
void ApiHelper::SetTimeframeResult(IndicatorData &data, int index, string value, string bull) {
   switch(index) {
      case 0:
         data.ThirtyMinuteValue = value;
         break;
      case 1:
         data.HourValue = value;
         break;
      case 2:
         data.FourHourValue = value;
         break;
      case 3:
         data.DayValue = value;
         break;
      default:
         return;
   }
   data.Bulls[index] = bull;
}

/// @brief 读取最近已收盘 K 线的开盘时间，用作同周期快照标识。
/// @param barTime 输出最近已收盘 K 线的开盘时间。
/// @param symbol 交易品种。
/// @param timeframe 指标周期。
/// @return 时间序列已就绪且时间有效时返回 true。
bool ApiHelper::TryGetClosedBarTime(datetime &barTime, string symbol, ENUM_TIMEFRAMES timeframe) {
   barTime = 0;
   ResetLastError();
   barTime = iTime(symbol, timeframe, 1);
   if(barTime <= 0) {
      int errorCode = GetLastError();
      if(!IsExpectedMaDataError(errorCode))
         PrintFormat("读取最近已收盘 K 线时间失败，品种=%s，周期=%s，shift=1，错误码=%d", symbol, EnumToString(timeframe), errorCode);
      return false;
   }
   return true;
}

/// @brief 判断错误码是否表示历史或指标数据仍在正常加载。
/// @param errorCode GetLastError 返回的 MQL5 运行时错误码。
/// @return 数据尚未准备完成或没有错误时返回 true。
bool ApiHelper::IsExpectedMaDataError(int errorCode) {
   return errorCode == ERR_SUCCESS || errorCode == ERR_HISTORY_NOT_FOUND || errorCode == ERR_INDICATOR_DATA_NOT_FOUND;
}

/// @brief 释放单个均线指标句柄，并在失败后立即记录错误码。
/// @param handle 待释放的句柄；无论成功失败，调用后一律置为 INVALID_HANDLE，避免重复释放失效句柄。
/// @return 句柄已经无效、成功释放或已被终端释放（错误码 4807）时返回 true；其他失败时记录错误并返回 false。
bool ApiHelper::ReleaseMaHandle(int &handle) {
   if(handle == INVALID_HANDLE)
      return true;

   int releasedHandle = handle;
   ResetLastError();
   bool released = IndicatorRelease(handle);
   int errorCode = GetLastError();
   handle = INVALID_HANDLE;
   if(released || errorCode == ERR_INDICATOR_WRONG_HANDLE)
      return true;

   PrintFormat("释放均线句柄失败，句柄=%d，错误码=%d", releasedHandle, errorCode);
   return false;
}

/// @brief 释放全部行情分析指标句柄，并在全部成功后清除对应交易品种。
/// @return 全部句柄已经无效或成功释放时返回 true。
bool ApiHelper::ReleaseMaHandles() {
   bool allReleased = true;
   for(int i = 0; i < 4; i++) {
      if(!ReleaseMaHandle(mMaCrossShortHandles[i]))
         allReleased = false;
      if(!ReleaseMaHandle(mMaCrossLongHandles[i]))
         allReleased = false;
      if(!ReleaseMaHandle(mMaArrangeShortHandles[i]))
         allReleased = false;
      if(!ReleaseMaHandle(mMaArrangeMiddleHandles[i]))
         allReleased = false;
      if(!ReleaseMaHandle(mMaArrangeLongHandles[i]))
         allReleased = false;
      if(!ReleaseMaHandle(mRsiHandles[i]))
         allReleased = false;
      if(!ReleaseMaHandle(mMacdHandles[i]))
         allReleased = false;
      if(!ReleaseMaHandle(mAdxWilderHandles[i]))
         allReleased = false;
   }
   if(allReleased)
      mMaHandleSymbol = "";
   return allReleased;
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
/// @return 短均线高于长均线为多、低于长均线为空、重合为中性；数据不足时标记为不可用。
IndicatorData ApiHelper::getMaCross(string symbol) {
   IndicatorData mData;
   mData.Label = "均线关系";
   if(!EnsureMaHandles(symbol)) {
      for(int i = 0; i < 4; i++)
         SetTimeframeResult(mData, i, "数据不可用", "NULL");
      return mData;
   }

   for(int i = 0; i < 4; i++) {
      ENUM_TIMEFRAMES timeframe = GetAnalysisTimeframe(i);
      double shortValue = EMPTY_VALUE;
      double longValue = EMPTY_VALUE;
      datetime barTimeBefore = 0;
      bool barTimeReady = TryGetClosedBarTime(barTimeBefore, symbol, timeframe);
      bool shortReady = TryCopyClosedMaValue(shortValue, mMaCrossShortHandles[i], symbol, timeframe, mIndicatorInput.ShortMaCross, mIndicatorInput.maCrossShift);
      bool longReady = TryCopyClosedMaValue(longValue, mMaCrossLongHandles[i], symbol, timeframe, mIndicatorInput.LongMaCross, mIndicatorInput.maCrossShift);
      datetime barTimeAfter = 0;
      bool sameBar = TryGetClosedBarTime(barTimeAfter, symbol, timeframe) && barTimeReady && barTimeBefore == barTimeAfter;
      if(!sameBar || !shortReady || !longReady) {
         SetTimeframeResult(mData, i, "数据不可用", "NULL");
      } else if(shortValue > longValue) {
         SetTimeframeResult(mData, i, "多头关系", "true");
      } else if(shortValue < longValue) {
         SetTimeframeResult(mData, i, "空头关系", "false");
      } else {
         SetTimeframeResult(mData, i, "均线重合", "NULL");
      }
   }
   return mData;
}
//+------------------------------------------------------------------+
/// @brief 统计指定品种四个周期最近已收盘 MACD 主线与信号线的多空关系。
/// @param symbol 要分析的交易品种。
/// @return 主线高于信号线为多、低于信号线为空、重合或数据不可用为中性。
IndicatorData ApiHelper::getMacdCross(string symbol) {
   IndicatorData demo;
   demo.Label = "macd关系";
   if(!EnsureMaHandles(symbol)) {
      for(int i = 0; i < 4; i++)
         SetTimeframeResult(demo, i, "数据不可用", "NULL");
      return demo;
   }
   for(int i = 0; i < 4; i++) {
      ENUM_TIMEFRAMES timeframe = GetAnalysisTimeframe(i);
      double mainValue = EMPTY_VALUE;
      double signalValue = EMPTY_VALUE;
      if(!TryCopyClosedMacdValues(mainValue, signalValue, mMacdHandles[i], symbol, timeframe))
         SetTimeframeResult(demo, i, "数据不可用", "NULL");
      else if(mainValue > signalValue)
         SetTimeframeResult(demo, i, "多头关系", "true");
      else if(mainValue < signalValue)
         SetTimeframeResult(demo, i, "空头关系", "false");
      else
         SetTimeframeResult(demo, i, "双线重合", "NULL");
   }
   return demo;
}
/// @brief 统计指定品种四个周期最近已收盘 MACD 主线的零轴位置。
/// @param symbol 要分析的交易品种。
/// @return 主线在零轴上方时为多、下方时为空、等于零时为中性。
IndicatorData ApiHelper::getMacdZero(string symbol) {
   IndicatorData demo;
   demo.Label = "macd0轴";
   if(!EnsureMaHandles(symbol)) {
      for(int i = 0; i < 4; i++)
         SetTimeframeResult(demo, i, "数据不可用", "NULL");
      return demo;
   }
   for(int i = 0; i < 4; i++) {
      ENUM_TIMEFRAMES timeframe = GetAnalysisTimeframe(i);
      double mainValue = EMPTY_VALUE;
      double signalValue = EMPTY_VALUE;
      if(!TryCopyClosedMacdValues(mainValue, signalValue, mMacdHandles[i], symbol, timeframe))
         SetTimeframeResult(demo, i, "数据不可用", "NULL");
      else if(mainValue > 0)
         SetTimeframeResult(demo, i, "0轴上方", "true");
      else if(mainValue < 0)
         SetTimeframeResult(demo, i, "0轴下方", "false");
      else
         SetTimeframeResult(demo, i, "位于0轴", "NULL");
   }
   return demo;
}
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 执行外部 API 请求并分发到对应交易或查询逻辑（含按票号平仓、改止盈止损、删挂单、改挂单）。
/// @param txt API 路径和查询参数文本。
/// @return 处理结果文本；交易类请求成功时含“成功”，失败时含“失败”及原因，未识别的请求返回空字符串。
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
      return AppendOrderChartScreenshots("OK", Symbol());
   } else if(txt == StringConsts::Sell()) {
      Sell();
      return AppendOrderChartScreenshots("OK", Symbol());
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
   } else if(StringFind(txt, "/api/GetChartHistory?") == 0) {
      return GetChartHistory(txt);
   } else if(txt == "/api/GetTodayEconomicCalendar") {
      return GetTodayEconomicCalendar();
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
      return AppendOrderChartScreenshots("挂多单成功", Symbol());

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
      return AppendOrderChartScreenshots("挂空单成功", Symbol());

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
      double tpPrice=0;
      string orderComment="";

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

         if(kv[0]=="Tp")
            tpPrice = StringToDouble(kv[1]);

         if(kv[0]=="Comment")
            orderComment = kv[1];
      }

      Print("Symbol=",mSymbol);
      Print("Lot=",Lot);
      Print("Sl=",Sl);
      Print("Tp=",tpPrice);
      int digits = (int)SymbolInfoInteger(mSymbol, SYMBOL_DIGITS);
      double stopLoss = NormalizeDouble(Sl, digits);
      double takeProfit = NormalizeDouble(tpPrice, digits);
      mJiaoyi.buyWithPrice(mSymbol,Lot,stopLoss,takeProfit,orderComment,mInputModel.Magic);
      if(!mJiaoyi.getLastSendOk())
         return OrderFailureText("开多单", mJiaoyi.getLastRetcode());
      return AppendOrderChartScreenshots("开多单成功", mSymbol);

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
      double tpPrice=0;
      string orderComment="";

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

         if(kv[0]=="Tp")
            tpPrice = StringToDouble(kv[1]);

         if(kv[0]=="Comment")
            orderComment = kv[1];
      }

      Print("Symbol=",mSymbol);
      Print("Lot=",Lot);
      Print("Sl=",Sl);
      Print("Tp=",tpPrice);
      int digits = (int)SymbolInfoInteger(mSymbol, SYMBOL_DIGITS);
      double stopLoss = NormalizeDouble(Sl, digits);
      double takeProfit = NormalizeDouble(tpPrice, digits);
      mJiaoyi.sellWithPrice(mSymbol,Lot,stopLoss,takeProfit,orderComment,mInputModel.Magic);
      if(!mJiaoyi.getLastSendOk())
         return OrderFailureText("开空单", mJiaoyi.getLastRetcode());
      return AppendOrderChartScreenshots("开空单成功", mSymbol);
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
      if(!mJiaoyi.getLastSendOk())
         return OrderFailureText("挂多单", mJiaoyi.getLastRetcode());
      return AppendOrderChartScreenshots("挂多单成功", mSymbol);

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
      if(!mJiaoyi.getLastSendOk())
         return OrderFailureText("挂空单", mJiaoyi.getLastRetcode());
      return AppendOrderChartScreenshots("挂空单成功", mSymbol);
   } else if(StringConsts::StartWith(txt,"/api/ClosePosition?")) {
      // 按票号平仓：全平指定 ticket 的持仓，平仓请求沿用持仓自身的魔术号。
      int pos = StringFind(txt,"?");
      if(pos < 0)
         return "";

      string query = StringSubstr(txt,pos+1);

      string params[];
      int count = StringSplit(query,'&',params);

      ulong ticket = 0;

      for(int i=0;i<count;i++) {
         string kv[];
         int n = StringSplit(params[i],'=',kv);
         if(n!=2) continue;

         if(kv[0]=="Ticket")
            ticket = (ulong)StringToInteger(kv[1]);
      }

      if(ticket == 0)
         return "平仓失败：票号不合法";
      if(!PositionSelectByTicket(ticket))
         return "平仓失败：持仓不存在";

      string mSymbol = PositionGetString(POSITION_SYMBOL);
      long posType = PositionGetInteger(POSITION_TYPE);
      double volume = PositionGetDouble(POSITION_VOLUME);
      long posMagic = PositionGetInteger(POSITION_MAGIC);

      MqlTradeRequest request = {};
      MqlTradeResult result = {};
      ZeroMemory(request);
      ZeroMemory(result);
      request.action = TRADE_ACTION_DEAL;
      request.symbol = mSymbol;
      request.volume = volume;
      request.type = (posType == POSITION_TYPE_BUY) ? ORDER_TYPE_SELL : ORDER_TYPE_BUY;
      request.price = (posType == POSITION_TYPE_BUY) ? SymbolInfoDouble(mSymbol, SYMBOL_BID) : SymbolInfoDouble(mSymbol, SYMBOL_ASK);
      request.deviation = 100;
      request.type_filling = mUtil.GetFILLINGMODE(mSymbol);
      request.position = ticket;
      request.magic = posMagic;

      if(!OrderSend(request, result))
         return OrderFailureText("平仓", result.retcode);
      if(result.retcode != TRADE_RETCODE_DONE && result.retcode != TRADE_RETCODE_DONE_PARTIAL)
         return OrderFailureText("平仓", result.retcode);
      return "平仓成功";
   } else if(StringConsts::StartWith(txt,"/api/ModifyPosition?")) {
      // 按票号修改持仓止盈止损：Sl、Tp 为绝对价格，0 表示清除。
      int pos = StringFind(txt,"?");
      if(pos < 0)
         return "";

      string query = StringSubstr(txt,pos+1);

      string params[];
      int count = StringSplit(query,'&',params);

      ulong ticket = 0;
      double slPrice = 0;
      double tpPrice = 0;

      for(int i=0;i<count;i++) {
         string kv[];
         int n = StringSplit(params[i],'=',kv);
         if(n!=2) continue;

         if(kv[0]=="Ticket")
            ticket = (ulong)StringToInteger(kv[1]);

         if(kv[0]=="Sl")
            slPrice = StringToDouble(kv[1]);

         if(kv[0]=="Tp")
            tpPrice = StringToDouble(kv[1]);
      }

      if(ticket == 0)
         return "修改止盈止损失败：票号不合法";
      if(!PositionSelectByTicket(ticket))
         return "修改止盈止损失败：持仓不存在";

      string mSymbol = PositionGetString(POSITION_SYMBOL);
      int digits = (int)SymbolInfoInteger(mSymbol, SYMBOL_DIGITS);

      MqlTradeRequest request = {};
      MqlTradeResult result = {};
      ZeroMemory(request);
      ZeroMemory(result);
      request.action = TRADE_ACTION_SLTP;
      request.symbol = mSymbol;
      request.position = ticket;
      request.sl = NormalizeDouble(slPrice, digits);
      request.tp = NormalizeDouble(tpPrice, digits);

      if(!OrderSend(request, result))
         return OrderFailureText("修改止盈止损", result.retcode);
      if(result.retcode != TRADE_RETCODE_DONE)
         return OrderFailureText("修改止盈止损", result.retcode);
      return "修改止盈止损成功";
   } else if(StringConsts::StartWith(txt,"/api/DeleteOrder?")) {
      // 按票号删除挂单：删除指定 ticket 的未成交挂单。
      int pos = StringFind(txt,"?");
      if(pos < 0)
         return "";

      string query = StringSubstr(txt,pos+1);

      string params[];
      int count = StringSplit(query,'&',params);

      ulong ticket = 0;

      for(int i=0;i<count;i++) {
         string kv[];
         int n = StringSplit(params[i],'=',kv);
         if(n!=2) continue;

         if(kv[0]=="Ticket")
            ticket = (ulong)StringToInteger(kv[1]);
      }

      if(ticket == 0)
         return "删除挂单失败：票号不合法";
      if(!OrderSelect(ticket))
         return "删除挂单失败：挂单不存在";

      MqlTradeRequest request = {};
      MqlTradeResult result = {};
      ZeroMemory(request);
      ZeroMemory(result);
      request.action = TRADE_ACTION_REMOVE;
      request.order = ticket;

      if(!OrderSend(request, result))
         return OrderFailureText("删除挂单", result.retcode);
      if(result.retcode != TRADE_RETCODE_DONE)
         return OrderFailureText("删除挂单", result.retcode);
      return "删除挂单成功";
   } else if(StringConsts::StartWith(txt,"/api/ModifyOrder?")) {
      // 按票号修改挂单：挂单价格与有效期保持不变，Sl、Tp 为绝对价格，0 表示清除。
      int pos = StringFind(txt,"?");
      if(pos < 0)
         return "";

      string query = StringSubstr(txt,pos+1);

      string params[];
      int count = StringSplit(query,'&',params);

      ulong ticket = 0;
      double slPrice = 0;
      double tpPrice = 0;

      for(int i=0;i<count;i++) {
         string kv[];
         int n = StringSplit(params[i],'=',kv);
         if(n!=2) continue;

         if(kv[0]=="Ticket")
            ticket = (ulong)StringToInteger(kv[1]);

         if(kv[0]=="Sl")
            slPrice = StringToDouble(kv[1]);

         if(kv[0]=="Tp")
            tpPrice = StringToDouble(kv[1]);
      }

      if(ticket == 0)
         return "修改挂单失败：票号不合法";
      if(!OrderSelect(ticket))
         return "修改挂单失败：挂单不存在";

      string mSymbol = OrderGetString(ORDER_SYMBOL);
      int digits = (int)SymbolInfoInteger(mSymbol, SYMBOL_DIGITS);

      MqlTradeRequest request = {};
      MqlTradeResult result = {};
      ZeroMemory(request);
      ZeroMemory(result);
      request.action = TRADE_ACTION_MODIFY;
      request.order = ticket;
      request.symbol = mSymbol;
      request.type = (ENUM_ORDER_TYPE)OrderGetInteger(ORDER_TYPE);
      request.price = NormalizeDouble(OrderGetDouble(ORDER_PRICE_OPEN), digits);
      request.sl = NormalizeDouble(slPrice, digits);
      request.tp = NormalizeDouble(tpPrice, digits);
      request.type_time = (ENUM_ORDER_TIME)OrderGetInteger(ORDER_TYPE_TIME);
      request.expiration = (datetime)OrderGetInteger(ORDER_TIME_EXPIRATION);

      if(!OrderSend(request, result))
         return OrderFailureText("修改挂单", result.retcode);
      if(result.retcode != TRADE_RETCODE_DONE)
         return OrderFailureText("修改挂单", result.retcode);
      return "修改挂单成功";
   }


   return "";
}
//+------------------------------------------------------------------+
/// @brief 将交易品种转换成安全的截图文件名片段。
/// @param symbol 原始交易品种。
/// @return 替换 Windows 文件名保留字符后的品种文本。
string ApiHelper::SanitizeChartFilePart(string symbol) {
   if(symbol == "")
      symbol = Symbol();
   StringReplace(symbol, "\\", "_");
   StringReplace(symbol, "/", "_");
   StringReplace(symbol, ":", "_");
   StringReplace(symbol, "*", "_");
   StringReplace(symbol, "?", "_");
   StringReplace(symbol, "\"", "_");
   StringReplace(symbol, "<", "_");
   StringReplace(symbol, ">", "_");
   StringReplace(symbol, "|", "_");
   return symbol;
}

//+------------------------------------------------------------------+
/// @brief 截取指定品种的 H1、H4 和 D1 K 线图。
/// @param symbol 要截取的交易品种；为空时使用当前图表品种。
/// @return 以键值对形式返回成功生成的截图路径。
string ApiHelper::CaptureOrderCharts(string symbol) {
   if(symbol == "")
      symbol = Symbol();
   if(!SymbolSelect(symbol, true)) {
      Print("无法选择截图品种: ", symbol, ", error=", GetLastError());
      return "";
   }

   FolderCreate("OpenOrdersCharts");
   ENUM_TIMEFRAMES periods[3] = { PERIOD_H1, PERIOD_H4, PERIOD_D1 };
   string labels[3] = { "H1", "H4", "D1" };
   string safeSymbol = SanitizeChartFilePart(symbol);
   string stamp = IntegerToString((int)TimeLocal());
   string result = "";

   for(int i = 0; i < 3; i++) {
      long chartId = ChartOpen(symbol, periods[i]);
      if(chartId <= 0) {
         Print("无法打开截图图表: ", symbol, " ", labels[i], ", error=", GetLastError());
         continue;
      }

      ChartSetInteger(chartId, CHART_WIDTH_IN_PIXELS, 1280);
      ChartSetInteger(chartId, CHART_HEIGHT_IN_PIXELS, 720);
      ChartSetInteger(chartId, CHART_AUTOSCROLL, false);
      ChartSetInteger(chartId, CHART_SHIFT, false);
      ChartRedraw(chartId);

      string relativePath = StringFormat("OpenOrdersCharts\\%s_%s_%s.png", safeSymbol, stamp, labels[i]);
      ResetLastError();
      bool saved = ChartScreenShot(chartId, relativePath, 1280, 720, ALIGN_RIGHT);
      int screenshotError = GetLastError();
      ChartClose(chartId);
      if(!saved) {
         Print("无法保存截图: ", relativePath, ", error=", screenshotError);
         continue;
      }

      string absolutePath = StringFormat("%s\\MQL5\\Files\\%s", TerminalInfoString(TERMINAL_DATA_PATH), relativePath);
      if(result != "")
         result += ";";
      result += StringFormat("Screenshot%s=%s", labels[i], absolutePath);
   }
   return result;
}

//+------------------------------------------------------------------+
/// @brief 将订单截图路径追加到接口响应中。
/// @param response 原始订单处理结果。
/// @param symbol 截图对应的交易品种。
/// @return 追加截图路径后的接口响应。
string ApiHelper::AppendOrderChartScreenshots(string response, string symbol) {
   string screenshots = CaptureOrderCharts(symbol);
   if(screenshots == "")
      return response;
   if(response != "")
      response += ";";
   return response + screenshots;
}

//+------------------------------------------------------------------+
/// @brief 按操作名称和交易服务器返回码生成下单失败回传文本。
/// @param actionText 操作名称，取值为开多单、开空单、挂多单或挂空单。
/// @param retcode 交易服务器返回码（MqlTradeResult.retcode）。
/// @return 形如“开多单失败：无效止损（retcode=10016）”的文本；未收录的返回码原因记为未知错误，原文返回码始终保留在文本末尾。
string ApiHelper::OrderFailureText(string actionText, uint retcode) {
   string reason = "未知错误";
   switch(retcode) {
      case 10004: reason = "重新报价"; break;
      case 10006: reason = "请求被拒绝"; break;
      case 10014: reason = "手数无效"; break;
      case 10015: reason = "价格无效"; break;
      case 10016: reason = "无效止损"; break;
      case 10017: reason = "交易被禁用"; break;
      case 10018: reason = "市场已关闭"; break;
      case 10019: reason = "资金不足"; break;
   }
   return actionText + "失败：" + reason + "（retcode=" + IntegerToString((long)retcode) + "）";
}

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
/// @brief 创建 API 助手并将全部行情分析指标句柄初始化为无效状态。
/// @param magic EA 用于识别自有交易的魔术号。
/// @note 构造时保留既有的交互组件自检调用，不创建指标句柄。
ApiHelper::ApiHelper(int magic) {
   Tp=500;
   InteractionHelper::Test();
   mMagic = magic;
   mAdxWilderPeriod = 14;
   mMaHandleSymbol = "";
   for(int i = 0; i < 4; i++) {
      mMaCrossShortHandles[i] = INVALID_HANDLE;
      mMaCrossLongHandles[i] = INVALID_HANDLE;
      mMaArrangeShortHandles[i] = INVALID_HANDLE;
      mMaArrangeMiddleHandles[i] = INVALID_HANDLE;
      mMaArrangeLongHandles[i] = INVALID_HANDLE;
      mRsiHandles[i] = INVALID_HANDLE;
      mMacdHandles[i] = INVALID_HANDLE;
      mAdxWilderHandles[i] = INVALID_HANDLE;
   }
}

/// @brief 析构 API 助手并释放仍然有效的行情分析指标句柄。
ApiHelper::~ApiHelper() {
   ReleaseMaHandles();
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
   mJiaoyi.sell(Symbol(), lot, sl, tp, mInputModel.Rate, "Sell Order", mMagic);
//} else {
// MessageBox("没有收线 不能开仓");
//}
}
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 计算指定品种四个周期的经典枢轴支撑位、中心位和阻力位。
/// @param symbol 要分析的交易品种。
/// @return 使用各周期 shift=1 已收盘 K 线计算的 R3 至 S3 价格；数据不足时标记为不可用。
IndicatorData ApiHelper::getPivotPoints(string symbol) {
   IndicatorData data;
   data.Label = "枢轴点";
   for(int i = 0; i < 4; i++) {
      ENUM_TIMEFRAMES timeframe = GetAnalysisTimeframe(i);
      string value = "";
      if(TryGetClassicPivotLevels(value, symbol, timeframe))
         SetTimeframeResult(data, i, value, "NULL");
      else
         SetTimeframeResult(data, i, "数据不可用", "NULL");
   }
   return data;
}

/// @brief 统计指定品种四个周期最近已收盘 K 线的 14 周期 Wilder ADX 强度和方向。
/// @param symbol 要分析的交易品种。
/// @return ADX 小于 20 为弱趋势、20 至 25 为趋势形成、25 至 50 为强趋势、50 以上为极强趋势；+DI 与 -DI 决定方向。
IndicatorData ApiHelper::getAdxWilder(string symbol) {
   IndicatorData data;
   data.Label = "ADXWilder";
   if(!EnsureMaHandles(symbol)) {
      for(int i = 0; i < 4; i++)
         SetTimeframeResult(data, i, "数据不可用", "NULL");
      return data;
   }

   for(int i = 0; i < 4; i++) {
      ENUM_TIMEFRAMES timeframe = GetAnalysisTimeframe(i);
      double adxValue = EMPTY_VALUE;
      double plusDiValue = EMPTY_VALUE;
      double minusDiValue = EMPTY_VALUE;
      if(!TryCopyClosedAdxWilderValues(adxValue, plusDiValue, minusDiValue, mAdxWilderHandles[i], symbol, timeframe)) {
         SetTimeframeResult(data, i, "数据不可用", "NULL");
         continue;
      }

      string strength = "弱趋势";
      if(adxValue >= 50.0)
         strength = "极强趋势";
      else if(adxValue >= 25.0)
         strength = "强趋势";
      else if(adxValue >= 20.0)
         strength = "趋势形成";
      string value = "ADX=" + DoubleToString(adxValue, 2) +
                     ";强度=" + strength +
                     ";+DI=" + DoubleToString(plusDiValue, 2) +
                     ";-DI=" + DoubleToString(minusDiValue, 2);
      if(plusDiValue > minusDiValue)
         SetTimeframeResult(data, i, value, "true");
      else if(plusDiValue < minusDiValue)
         SetTimeframeResult(data, i, value, "false");
      else
         SetTimeframeResult(data, i, value, "NULL");
   }
   return data;
}

/// @brief 汇总指定品种的全部行情分析指标并序列化为 JSON。
/// @param symbol 要分析的交易品种。
/// @return 包含 M30、H1、H4、D1 指标、Wilder ADX 和经典枢轴点快照的 JSON 数组。
string ApiHelper::Indicator(string symbol) {
   printf("开始获取指标数据");
   EnsureMaHandles(symbol);
   IndicatorData mData[8];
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
   IndicatorData adxWilder = getAdxWilder(symbol);
   mData[6] = adxWilder;
   IndicatorData pivotPoints = getPivotPoints(symbol);
   mData[7] = pivotPoints;
   string result =   convertToJson(mData);
   printf("指标数据是:");
   printf(result);
   return result;
}
/// @brief 统计指定品种四个周期最近已收盘 K 线的 RSI 值。
/// @param symbol 要分析的交易品种。
/// @return RSI 大于 50 为多、小于 50 为空、等于 50 为中性的指标数据。
IndicatorData ApiHelper::getRsi(string symbol) {
   IndicatorData demo;
   demo.Label = "RsiValue";
   if(!EnsureMaHandles(symbol)) {
      for(int i = 0; i < 4; i++)
         SetTimeframeResult(demo, i, "数据不可用", "NULL");
      return demo;
   }
   for(int i = 0; i < 4; i++) {
      ENUM_TIMEFRAMES timeframe = GetAnalysisTimeframe(i);
      double value = EMPTY_VALUE;
      if(!TryCopyClosedRsiValue(value, mRsiHandles[i], symbol, timeframe))
         SetTimeframeResult(demo, i, "数据不可用", "NULL");
      else if(value > 50)
         SetTimeframeResult(demo, i, DoubleToString(value, 2), "true");
      else if(value < 50)
         SetTimeframeResult(demo, i, DoubleToString(value, 2), "false");
      else
         SetTimeframeResult(demo, i, DoubleToString(value, 2), "NULL");
   }
   return demo;
}
/// @brief 更新行情分析参数并使旧均线句柄失效。
/// @param m EA 输入参数生成的指标配置。
/// @note 下次初始化或读取指标时会使用新参数重新创建均线句柄。
void ApiHelper::setIndicatorInput(IndicatorInput & m) {
   ReleaseMaHandles();
   mIndicatorInput = m;
}
//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 序列化各周期指标及方向，数组遍历使用统一的有符号长度。
/// @param d 待序列化的指标数据数组。
/// @return JSON 数组文本，未知多空方向沿用 jsonbool 转换为 null。
string ApiHelper::convertToJson(IndicatorData & d[]) {
   string json = "[";
   for(int i = 0; i < ArraySize(d); i++) {
      IndicatorData m = d[i];
      uint length = m.Bulls.Size();
      json += "{";
      json += "\"Label\":" + (m.Label == NULL ? NULL : ("\"" + m.Label + "")) + "\",";
      json += "\"ThirtyMinuteValue\":" + (m.Label == NULL ? NULL : ("\"" + m.ThirtyMinuteValue + "")) + "\",";
      json += "\"HourValue\":" + (m.Label == NULL ? NULL : ("\"" + m.HourValue + "")) + "\",";
      json += "\"FourHourValue\":" + (m.Label == NULL ? NULL : ("\"" + m.FourHourValue + "")) + "\",";
      json += "\"DayValue\":" + (m.Label == NULL ? NULL : ("\"" + m.DayValue + "\"")) + ",";
      json += "\"Bulls\":[" + jsonbool(m.Bulls[0]) + ",";
      for(int j = 1; j < ArraySize(m.Bulls) - 1; j++) {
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
/// @brief 按当前图表品种及模型参数提交自定义买入挂单。
/// @param m 挂单模型，包含价格、手数和止损止盈换算点数。
/// @note 换算后的止损止盈点数沿用向零截断到 int 的规则；提交结果由交易帮助器处理。
void ApiHelper::BuyGua(GuaModelEntity & m) {
   double slPrice = 0;
   double tpPrice = 0;
   string symbol = Symbol();
   double price =  m.GuaStartPrice;
   ulong result = mJiaoyi.buygua(price, symbol, m.GuaLot, (int)(m.GuaSl * mInputModel.Rate), (int)(m.GuaTp * mInputModel.Rate), "自定义挂单", mInputModel.Magic);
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
/// @brief 按当前图表品种及模型参数提交自定义卖出挂单。
/// @param m 挂单模型，包含价格、手数和止损止盈换算点数。
/// @note 换算后的止损止盈点数沿用向零截断到 int 的规则；提交结果由交易帮助器处理。
void ApiHelper::SellGua(GuaModelEntity & m) {
   double slPrice = 0;
   double tpPrice = 0;
   string symbol = Symbol();

   double price =  m.GuaStartPrice ;

   ulong result = mJiaoyi.sellgua(price, symbol, m.GuaLot, (int)(m.GuaSl * mInputModel.Rate), (int)(m.GuaTp * mInputModel.Rate), "自定义挂单", mInputModel.Magic);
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
/// @brief 按漂移规则开多，实现见类声明处的接口说明。
/// @note 止损位下移后先做方向校验；市价与挂单两条路径的发送结果都经 mJiaoyi 记录，失败时如实回传原因与服务器返回码，不附订单截图。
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
      if(!mJiaoyi.getLastSendOk())
         return OrderFailureText("开多单", mJiaoyi.getLastRetcode());
      return AppendOrderChartScreenshots("开多单成功", mSymbol);
   }

   double guaPrice = NormalizeDouble(stopLoss + stopLossPoint * pricePoint, digits);
   double tpPrice = 0;
   if(tpPoint > 0)
      tpPrice = NormalizeDouble(guaPrice + tpPoint * pricePoint, digits);
   mJiaoyi.buyguaWithSlPriceAndTpPrice(guaPrice, mSymbol, Lot, stopLoss, tpPrice, "漂移止损挂多单", mInputModel.Magic);
   if(!mJiaoyi.getLastSendOk())
      return OrderFailureText("挂多单", mJiaoyi.getLastRetcode());
   return AppendOrderChartScreenshots("挂多单成功", mSymbol);
}
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 按漂移规则开空，实现见类声明处的接口说明。
/// @note 止损位上移后先做方向校验；市价与挂单两条路径的发送结果都经 mJiaoyi 记录，失败时如实回传原因与服务器返回码，不附订单截图。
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
      if(!mJiaoyi.getLastSendOk())
         return OrderFailureText("开空单", mJiaoyi.getLastRetcode());
      return AppendOrderChartScreenshots("开空单成功", mSymbol);
   }

   double guaPrice = NormalizeDouble(stopLoss - stopLossPoint * pricePoint, digits);
   double tpPrice = 0;
   if(tpPoint > 0)
      tpPrice = NormalizeDouble(guaPrice - tpPoint * pricePoint, digits);
   mJiaoyi.sellguaWithSlPriceAndTpPrice(guaPrice, mSymbol, Lot, stopLoss, tpPrice, "漂移止损挂空单", mInputModel.Magic);
   if(!mJiaoyi.getLastSendOk())
      return OrderFailureText("挂空单", mJiaoyi.getLastRetcode());
   return AppendOrderChartScreenshots("挂空单成功", mSymbol);
}
