//+------------------------------------------------------------------+
//|                                           MacdRsiDivergence.mq5 |
//|                                       MACD + RSI 双指标背离指标   |
//|                                                                  |
//| 功能：在已收盘 K 线上确认价格摆动高/低点，比较相邻同类摆动点：   |
//|   底背离：价格创新低，而 MACD 主线和/或 RSI 抬高（不创新低）；    |
//|   顶背离：价格创新高，而 MACD 主线和/或 RSI 降低（不创新高）。    |
//| 信号画在较新的那个摆动点上，并额外提供类型缓冲区供 EA 读取：     |
//|   缓冲区 0：看涨（底）背离箭头；缓冲区 1：看跌（顶）背离箭头；    |
//|   缓冲区 2：看涨类型码；缓冲区 3：看跌类型码。                    |
//|   类型码：1=仅 MACD 背离，2=仅 RSI 背离，3=双指标共振；           |
//|           隐藏背离在类型码基础上加 10（11/12/13）；0=无信号。      |
//| 注意：摆动点需要右侧 InpRightBars 根已收盘 K 线才能确认，信号     |
//|   天然滞后 InpRightBars 根 K 线，确认后不再重绘。                 |
//+------------------------------------------------------------------+
#property copyright   "Hang"
#property version     "1.00"
#property description "MACD + RSI 双指标背离检测（仅已收盘 K 线，摆动点确认后不重绘）"

#property indicator_chart_window
#property indicator_buffers 4
#property indicator_plots   2

#property indicator_label1  "看涨背离"
#property indicator_type1   DRAW_ARROW
#property indicator_color1  clrLimeGreen
#property indicator_width1  2

#property indicator_label2  "看跌背离"
#property indicator_type2   DRAW_ARROW
#property indicator_color2  clrTomato
#property indicator_width2  2

//--- MACD 参数（周期单位：K 线根数）
input int    InpMacdFastPeriod   = 12;            // MACD 快线周期（根）
input int    InpMacdSlowPeriod   = 26;            // MACD 慢线周期（根）
input int    InpMacdSignalPeriod = 9;             // MACD 信号线周期（根）
//--- RSI 参数（周期单位：K 线根数）
input int    InpRsiPeriod        = 14;            // RSI 周期（根）
//--- 共用计算价格
input ENUM_APPLIED_PRICE InpAppliedPrice = PRICE_CLOSE; // 指标计算价格
//--- 摆动点与背离判定（单位：K 线根数）
input int    InpLeftBars         = 5;             // 摆动点左侧确认根数（根）
input int    InpRightBars        = 5;             // 摆动点右侧确认根数（根，信号滞后根数）
input int    InpMinPivotDistance = 10;            // 两个摆动点最小间隔（根）
input int    InpLookbackBars     = 500;           // 最长回溯根数（根）
//--- 背离组合方式
input bool   InpRequireBoth      = true;          // true=MACD 与 RSI 必须同时背离（共振）；false=任一背离即出信号
input bool   InpIncludeHidden    = false;         // 是否同时检测隐藏背离（默认关）
//--- 显示与提醒
input bool   InpDrawLines        = true;          // 是否绘制背离连线（价格线与信号线）
input bool   InpAlertPopup       = false;         // 是否弹窗提醒（新信号确认时）
input bool   InpAlertNotify      = false;         // 是否推送通知到手机端（新信号确认时）

//--- 指标缓冲区：0/1 为箭头绘图，2/3 为类型码数据（供 EA 通过 CopyBuffer 读取）
double g_bullArrowBuffer[];
double g_bearArrowBuffer[];
double g_bullTypeBuffer[];
double g_bearTypeBuffer[];

//--- MACD 指标句柄（0=MAIN_LINE 主线，1=SIGNAL_LINE 信号线；本指标只用主线）
int g_macdHandle = INVALID_HANDLE;
//--- RSI 指标句柄（0=主线）
int g_rsiHandle  = INVALID_HANDLE;

//--- 绘图对象统一前缀，便于重绘与卸载时清理
const string OBJECT_PREFIX = "MRDiv_";
//--- 最近一次已提醒的看涨摆动点时间，避免同一信号重复提醒
datetime g_lastBullAlertTime = 0;
//--- 最近一次已提醒的看跌摆动点时间，避免同一信号重复提醒
datetime g_lastBearAlertTime = 0;

//+------------------------------------------------------------------+
//| 指标初始化：创建 MACD、RSI 句柄并绑定缓冲区                        |
//| @return 初始化成功返回 INIT_SUCCEEDED；句柄创建失败返回           |
//|         INIT_FAILED 并且不保留任何已创建句柄                       |
//+------------------------------------------------------------------+
int OnInit()
{
   //--- 绑定缓冲区，统一按序列（shift）方式索引：下标即 K 线 shift，0 为当前未收盘 K 线
   SetIndexBuffer(0, g_bullArrowBuffer, INDICATOR_DATA);
   SetIndexBuffer(1, g_bearArrowBuffer, INDICATOR_DATA);
   SetIndexBuffer(2, g_bullTypeBuffer,   INDICATOR_DATA);
   SetIndexBuffer(3, g_bearTypeBuffer,   INDICATOR_DATA);
   ArraySetAsSeries(g_bullArrowBuffer, true);
   ArraySetAsSeries(g_bearArrowBuffer, true);
   ArraySetAsSeries(g_bullTypeBuffer,  true);
   ArraySetAsSeries(g_bearTypeBuffer,  true);

   //--- 箭头绘图设置：233 为上箭头，234 为下箭头；空值不绘制
   PlotIndexSetInteger(0, PLOT_ARROW, 233);
   PlotIndexSetInteger(1, PLOT_ARROW, 234);
   PlotIndexSetDouble(0, PLOT_EMPTY_VALUE, EMPTY_VALUE);
   PlotIndexSetDouble(1, PLOT_EMPTY_VALUE, EMPTY_VALUE);
   IndicatorSetInteger(INDICATOR_DIGITS, _Digits);

   //--- 创建指标句柄；任一失败时释放已创建句柄并整体失败，避免半初始化状态
   ResetLastError();
   g_macdHandle = iMACD(_Symbol, PERIOD_CURRENT, InpMacdFastPeriod, InpMacdSlowPeriod, InpMacdSignalPeriod, InpAppliedPrice);
   if(g_macdHandle == INVALID_HANDLE)
   {
      PrintFormat("创建 MACD 句柄失败，错误码=%d", GetLastError());
      return INIT_FAILED;
   }
   g_rsiHandle = iRSI(_Symbol, PERIOD_CURRENT, InpRsiPeriod, InpAppliedPrice);
   if(g_rsiHandle == INVALID_HANDLE)
   {
      PrintFormat("创建 RSI 句柄失败，错误码=%d", GetLastError());
      IndicatorRelease(g_macdHandle);
      g_macdHandle = INVALID_HANDLE;
      return INIT_FAILED;
   }
   return INIT_SUCCEEDED;
}

//+------------------------------------------------------------------+
//| 指标卸载：释放全部句柄并删除本指标绘制的对象                       |
//| @param  reason 卸载原因代码（终端自动传入，不参与逻辑）            |
//+------------------------------------------------------------------+
void OnDeinit(const int reason)
{
   if(g_macdHandle != INVALID_HANDLE)
   {
      IndicatorRelease(g_macdHandle);
      g_macdHandle = INVALID_HANDLE;
   }
   if(g_rsiHandle != INVALID_HANDLE)
   {
      IndicatorRelease(g_rsiHandle);
      g_rsiHandle = INVALID_HANDLE;
   }
   ObjectsDeleteAll(0, OBJECT_PREFIX);
   ChartRedraw();
}

//+------------------------------------------------------------------+
//| 主计算函数：每个 tick 调用；只读取已收盘 K 线（shift>=1）判定背离   |
//| @param  rates_total    当前可用 K 线总数                          |
//| @param  prev_calculated 上次计算已处理的 K 线数（本指标全量重算，  |
//|                         不依赖该值增量计算）                       |
//| @param  time           K 线时间数组                               |
//| @param  open           K 线开盘价数组（本指标不用）                 |
//| @param  high           K 线最高价数组                             |
//| @param  low            K 线最低价数组                             |
//| @param  close          K 线收盘价数组（本指标不用）                 |
//| @param  tick_volume    tick 量数组（本指标不用）                   |
//| @param  volume         真实成交量数组（本指标不用）                 |
//| @param  spread         点差数组（本指标不用）                      |
//| @return 本次处理后可用的 K 线总数；数据未就绪时返回 0              |
//+------------------------------------------------------------------+
int OnCalculate(const int rates_total,
                const int prev_calculated,
                const datetime &time[],
                const double &open[],
                const double &high[],
                const double &low[],
                const double &close[],
                const long &tick_volume[],
                const long &volume[],
                const int &spread[])
{
   //--- 历史不足以容纳左右确认区与最小摆动间隔时不计算，避免越界与误报
   int minBars = InpLeftBars + InpRightBars + InpMinPivotDistance + 2;
   if(rates_total < minBars)
      return 0;

   ArraySetAsSeries(time, true);
   ArraySetAsSeries(high, true);
   ArraySetAsSeries(low, true);

   //--- 本次最多回溯 InpLookbackBars 根，且不超過可用总数
   int limit = MathMin(rates_total, InpLookbackBars);
   double macdMain[];
   double rsiValue[];
   if(!LoadIndicatorData(limit, macdMain, rsiValue))
      return 0;

   //--- 先清空本次计算区间的输出，保证全量重算结果确定、无残留箭头
   for(int shift = 0; shift < limit; shift++)
   {
      g_bullArrowBuffer[shift] = EMPTY_VALUE;
      g_bearArrowBuffer[shift] = EMPTY_VALUE;
      g_bullTypeBuffer[shift]  = 0.0;
      g_bearTypeBuffer[shift]  = 0.0;
   }
   if(InpDrawLines)
      ObjectsDeleteAll(0, OBJECT_PREFIX);

   //--- 分别在摆动高点与摆动低点序列上评估相邻摆动点对
   EvaluatePivots(true,  limit, time, high, low, macdMain, rsiValue);
   EvaluatePivots(false, limit, time, high, low, macdMain, rsiValue);

   if(InpDrawLines)
      ChartRedraw();
   return rates_total;
}

//+------------------------------------------------------------------+
//| 读取 MACD 主线与 RSI 数值到序列数组                                |
//| @param  count    需要读取的根数（含当前未收盘 K 线占位）            |
//| @param  macdMain 输出：MACD 主线数组（缓冲区 0=MAIN_LINE），       |
//|                  按序列索引，下标即 shift                          |
//| @param  rsiValue 输出：RSI 数值数组（缓冲区 0=主线），按序列索引    |
//| @return 两个指标的计算根数都足够且复制成功时返回 true              |
//+------------------------------------------------------------------+
bool LoadIndicatorData(const int count, double &macdMain[], double &rsiValue[])
{
   //--- 指标尚未计算出足够根数时等待下一 tick，不使用不完整数据拼接信号
   if(BarsCalculated(g_macdHandle) < count || BarsCalculated(g_rsiHandle) < count)
      return false;

   ArraySetAsSeries(macdMain, true);
   ArraySetAsSeries(rsiValue, true);

   ResetLastError();
   int copiedMacd = CopyBuffer(g_macdHandle, 0, 0, count, macdMain);
   if(copiedMacd < count)
   {
      PrintFormat("复制 MACD 主线失败，需要 %d 根，实际 %d 根，错误码=%d", count, copiedMacd, GetLastError());
      return false;
   }
   ResetLastError();
   int copiedRsi = CopyBuffer(g_rsiHandle, 0, 0, count, rsiValue);
   if(copiedRsi < count)
   {
      PrintFormat("复制 RSI 失败，需要 %d 根，实际 %d 根，错误码=%d", count, copiedRsi, GetLastError());
      return false;
   }
   return true;
}

//+------------------------------------------------------------------+
//| 判断指定 shift 是否为摆动高点（严格大于左右两侧全部 K 线最高价）   |
//| @param  high  最高价数组（序列索引）                              |
//| @param  shift 待判断的 K 线 shift，必须已收盘且左右邻域完整         |
//| @return 是摆动高点返回 true；出现相等值按非摆动点处理              |
//+------------------------------------------------------------------+
bool IsPivotHigh(const double &high[], const int shift)
{
   double center = high[shift];
   if(!MathIsValidNumber(center))
      return false;
   for(int i = 1; i <= InpLeftBars; i++)
   {
      if(!MathIsValidNumber(high[shift + i]) || high[shift + i] >= center)
         return false;
   }
   for(int i = 1; i <= InpRightBars; i++)
   {
      if(!MathIsValidNumber(high[shift - i]) || high[shift - i] >= center)
         return false;
   }
   return true;
}

//+------------------------------------------------------------------+
//| 判断指定 shift 是否为摆动低点（严格小于左右两侧全部 K 线最低价）   |
//| @param  low   最低价数组（序列索引）                              |
//| @param  shift 待判断的 K 线 shift，必须已收盘且左右邻域完整         |
//| @return 是摆动低点返回 true；出现相等值按非摆动点处理              |
//+------------------------------------------------------------------+
bool IsPivotLow(const double &low[], const int shift)
{
   double center = low[shift];
   if(!MathIsValidNumber(center))
      return false;
   for(int i = 1; i <= InpLeftBars; i++)
   {
      if(!MathIsValidNumber(low[shift + i]) || low[shift + i] <= center)
         return false;
   }
   for(int i = 1; i <= InpRightBars; i++)
   {
      if(!MathIsValidNumber(low[shift - i]) || low[shift - i] <= center)
         return false;
   }
   return true;
}

//+------------------------------------------------------------------+
//| 评估一对同类摆动点是否构成背离                                     |
//| 边界定义（全部为严格比较，相等一律按不背离处理）：                  |
//|   常规底背离：价格新低更低，指标新低不更低（抬高）；                |
//|   常规顶背离：价格新高更高，指标新高不更高（降低）；                |
//|   隐藏底背离：价格新低抬高，指标新低降低（趋势延续型）；            |
//|   隐藏顶背离：价格新高降低，指标新高抬高（趋势延续型）。            |
//| @param  bullish    true=在摆动低点上找底背离；false=摆动高点顶背离 |
//| @param  newerShift 较新的摆动点 shift                             |
//| @param  olderShift 较旧的摆动点 shift                             |
//| @param  high       最高价数组（序列索引）                         |
//| @param  low        最低价数组（序列索引）                         |
//| @param  macd       MACD 主线数组（序列索引）                      |
//| @param  rsi        RSI 数组（序列索引）                           |
//| @return 类型码：0=无背离；1=仅 MACD；2=仅 RSI；3=双指标共振；      |
//|         隐藏背离在上述基础上加 10；要求共振时非 3（或 13）返回 0   |
//+------------------------------------------------------------------+
int EvaluatePair(const bool bullish,
                 const int newerShift,
                 const int olderShift,
                 const double &high[],
                 const double &low[],
                 const double &macd[],
                 const double &rsi[])
{
   double macdNewer = macd[newerShift];
   double macdOlder = macd[olderShift];
   double rsiNewer  = rsi[newerShift];
   double rsiOlder  = rsi[olderShift];
   if(!MathIsValidNumber(macdNewer) || !MathIsValidNumber(macdOlder)
      || !MathIsValidNumber(rsiNewer) || !MathIsValidNumber(rsiOlder))
      return 0;

   bool macdDiverges = false;
   bool rsiDiverges  = false;
   bool hidden       = false;
   if(bullish)
   {
      double priceNewer = low[newerShift];
      double priceOlder = low[olderShift];
      if(priceNewer < priceOlder)
      {
         //--- 常规底背离：价格更低的低点，指标更高的低点
         macdDiverges = (macdNewer > macdOlder);
         rsiDiverges  = (rsiNewer > rsiOlder);
      }
      else if(priceNewer > priceOlder && InpIncludeHidden)
      {
         //--- 隐藏底背离：价格更高的低点，指标更低的低点
         hidden       = true;
         macdDiverges = (macdNewer < macdOlder);
         rsiDiverges  = (rsiNewer < rsiOlder);
      }
   }
   else
   {
      double priceNewer = high[newerShift];
      double priceOlder = high[olderShift];
      if(priceNewer > priceOlder)
      {
         //--- 常规顶背离：价格更高的高点，指标更低的高点
         macdDiverges = (macdNewer < macdOlder);
         rsiDiverges  = (rsiNewer < rsiOlder);
      }
      else if(priceNewer < priceOlder && InpIncludeHidden)
      {
         //--- 隐藏顶背离：价格更低的高点，指标更高的高点
         hidden       = true;
         macdDiverges = (macdNewer > macdOlder);
         rsiDiverges  = (rsiNewer > rsiOlder);
      }
   }

   int code = 0;
   if(macdDiverges)
      code += 1;
   if(rsiDiverges)
      code += 2;
   if(code == 0)
      return 0;
   if(InpRequireBoth && code != 3)
      return 0;
   if(hidden)
      code += 10;
   return code;
}

//+------------------------------------------------------------------+
//| 扫描一侧（高点或低点）的全部摆动点，评估相邻摆动点对并发出信号     |
//| @param  bullish true=扫描摆动低点找底背离；false=摆动高点找顶背离 |
//| @param  limit   本次计算的最老 shift 上限（不含）                 |
//| @param  time    K 线时间数组（序列索引）                          |
//| @param  high    最高价数组（序列索引）                            |
//| @param  low     最低价数组（序列索引）                            |
//| @param  macd    MACD 主线数组（序列索引）                         |
//| @param  rsi     RSI 数组（序列索引）                              |
//+------------------------------------------------------------------+
void EvaluatePivots(const bool bullish,
                    const int limit,
                    const datetime &time[],
                    const double &high[],
                    const double &low[],
                    const double &macd[],
                    const double &rsi[])
{
   int previousShift = -1;
   //--- shift 的左右邻域都必须落在已复制范围内：shift+InpLeftBars 不超过 limit-1
   int oldestShift = limit - 1 - InpLeftBars;
   for(int shift = InpRightBars + 1; shift <= oldestShift; shift++)
   {
      bool isPivot = bullish ? IsPivotLow(low, shift) : IsPivotHigh(high, shift);
      if(!isPivot)
         continue;
      if(previousShift > 0)
      {
         int distance = shift - previousShift;
         if(distance >= InpMinPivotDistance)
         {
            int code = EvaluatePair(bullish, previousShift, shift, high, low, macd, rsi);
            if(code > 0)
               EmitSignal(bullish, previousShift, shift, code, time, high, low);
         }
      }
      previousShift = shift;
   }
}

//+------------------------------------------------------------------+
//| 落盘一个背离信号：写箭头与类型码缓冲区，可选绘制价格连线与提醒     |
//| @param  bullish    true=底背离（箭头落在低点下方价格处）；          |
//|                    false=顶背离（箭头落在高点价格处）               |
//| @param  newerShift 较新摆动点 shift（信号位置）                    |
//| @param  olderShift 较旧摆动点 shift（连线起点）                    |
//| @param  code       EvaluatePair 返回的类型码                      |
//| @param  time       K 线时间数组（序列索引）                        |
//| @param  high       最高价数组（序列索引）                          |
//| @param  low        最低价数组（序列索引）                          |
//+------------------------------------------------------------------+
void EmitSignal(const bool bullish,
                const int newerShift,
                const int olderShift,
                const int code,
                const datetime &time[],
                const double &high[],
                const double &low[])
{
   if(bullish)
   {
      g_bullArrowBuffer[newerShift] = low[newerShift];
      g_bullTypeBuffer[newerShift]  = code;
   }
   else
   {
      g_bearArrowBuffer[newerShift] = high[newerShift];
      g_bearTypeBuffer[newerShift]  = code;
   }

   if(InpDrawLines)
      DrawPriceLine(bullish, newerShift, olderShift, time, high, low);

   //--- 只有刚确认的摆动点（shift 恰为确认下限）才允许提醒，并按摆动点时间去重
   if(newerShift == InpRightBars + 1)
      NotifyNewSignal(bullish, code, time[newerShift]);
}

//+------------------------------------------------------------------+
//| 在价格图上绘制连接两个摆动点的背离连线（指标在副图窗口，不绘制）   |
//| @param  bullish    true=连接两个低点；false=连接两个高点           |
//| @param  newerShift 较新摆动点 shift                               |
//| @param  olderShift 较旧摆动点 shift                               |
//| @param  time       K 线时间数组（序列索引）                        |
//| @param  high       最高价数组（序列索引）                          |
//| @param  low        最低价数组（序列索引）                          |
//+------------------------------------------------------------------+
void DrawPriceLine(const bool bullish,
                   const int newerShift,
                   const int olderShift,
                   const datetime &time[],
                   const double &high[],
                   const double &low[])
{
   string name = StringFormat("%s%s_%I64d", OBJECT_PREFIX, bullish ? "Bull" : "Bear", (long)time[olderShift]);
   double olderPrice = bullish ? low[olderShift] : high[olderShift];
   double newerPrice = bullish ? low[newerShift] : high[newerShift];
   if(ObjectFind(0, name) >= 0)
      ObjectDelete(0, name);
   ResetLastError();
   if(!ObjectCreate(0, name, OBJ_TREND, 0, time[olderShift], olderPrice, time[newerShift], newerPrice))
   {
      PrintFormat("绘制背离连线失败，对象=%s，错误码=%d", name, GetLastError());
      return;
   }
   ObjectSetInteger(0, name, OBJPROP_COLOR, bullish ? clrLimeGreen : clrTomato);
   ObjectSetInteger(0, name, OBJPROP_WIDTH, 1);
   ObjectSetInteger(0, name, OBJPROP_STYLE, STYLE_DOT);
   ObjectSetInteger(0, name, OBJPROP_RAY_RIGHT, false);
   ObjectSetInteger(0, name, OBJPROP_SELECTABLE, false);
}

//+------------------------------------------------------------------+
//| 对刚确认的新信号按用户开关发送弹窗与手机推送（同一摆动点只发一次） |
//| @param  bullish   true=底背离；false=顶背离                       |
//| @param  code      类型码（见 EvaluatePair 说明）                  |
//| @param  pivotTime 信号摆动点的 K 线时间                           |
//+------------------------------------------------------------------+
void NotifyNewSignal(const bool bullish, const int code, const datetime pivotTime)
{
   if(bullish && pivotTime <= g_lastBullAlertTime)
      return;
   if(!bullish && pivotTime <= g_lastBearAlertTime)
      return;
   if(bullish)
      g_lastBullAlertTime = pivotTime;
   else
      g_lastBearAlertTime = pivotTime;

   if(!InpAlertPopup && !InpAlertNotify)
      return;
   string text = StringFormat("MACD+RSI %s背离 %s %s 摆动点 %s 类型码 %d",
                              bullish ? "底" : "顶",
                              _Symbol,
                              EnumToString(PERIOD_CURRENT),
                              TimeToString(pivotTime, TIME_DATE | TIME_MINUTES),
                              code);
   if(InpAlertPopup)
      Alert(text);
   if(InpAlertNotify)
      SendNotification(text);
}
//+------------------------------------------------------------------+
