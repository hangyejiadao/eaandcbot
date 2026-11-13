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
//|                                                                  |
//| 分层结构（本文件只保留入口与编排，逻辑按层拆到 Include/）：       |
//|   DivergenceData.mqh    数据层：从句柄读取 MACD / RSI 数值        |
//|   DivergencePivot.mqh   枢轴层：摆动高/低点判定                    |
//|   DivergenceCore.mqh    判定层：摆动点对背离评估（纯函数）         |
//|   DivergenceOutput.mqh  输出层：缓冲区落盘、连线绘制、提醒         |
//|   DivergenceScanner.mqh 扫描层：遍历摆动点并驱动判定与输出         |
//| 编译时请把整个 MacdRsiDivergence 文件夹放进 MQL5/Indicators/，    |
//| 保证 Include 子目录与本文件同级。                                 |
//+------------------------------------------------------------------+
#property copyright   "Hang"
#property version     "1.10"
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

//--- 分层实现（包含顺序即依赖顺序：数据 → 枢轴 → 判定 → 输出 → 扫描）
#include "Include/DivergenceData.mqh"
#include "Include/DivergencePivot.mqh"
#include "Include/DivergenceCore.mqh"
#include "Include/DivergenceOutput.mqh"
#include "Include/DivergenceScanner.mqh"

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
//| 编排：数据层取数 → 清空输出 → 扫描层分别评估高/低点两侧摆动点对     |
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

   //--- 本次最多回溯 InpLookbackBars 根，且不超过可用总数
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
