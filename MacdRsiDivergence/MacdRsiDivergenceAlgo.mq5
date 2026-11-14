//+------------------------------------------------------------------+
//|                                      MacdRsiDivergenceAlgo.mq5   |
//|                                              Hang                 |
//| 阶段 1：RSI 超卖/超买判断                                         |
//|                                                                  |
//| 说明：本阶段只读取已收盘 K 线的 RSI 并判断所处区间，不执行任何   |
//|       下单、平仓、挂单或订单修改操作。                           |
//+------------------------------------------------------------------+
#property copyright "Hang"
#property version   "1.00"
#property description "RSI 超卖/超买判断（阶段1：只判断，不交易）"

//--- RSI 参数
input int                InpRsiPeriod      = 14;             // RSI 周期（根）
input ENUM_APPLIED_PRICE InpAppliedPrice   = PRICE_CLOSE;    // 计算价格
input double             InpOversoldLevel  = 30.0;           // 超卖阈值
input double             InpOverboughtLevel= 70.0;           // 超买阈值

//--- RSI 区域
enum ENUM_RSI_ZONE
  {
   RSI_ZONE_UNKNOWN = 0,   // 未判断
   RSI_ZONE_OVERSOLD = 1,  // 超卖
   RSI_ZONE_NEUTRAL = 2,   // 中性
   RSI_ZONE_OVERBOUGHT = 3 // 超买
  };

int              g_rsiHandle          = INVALID_HANDLE;
datetime         g_lastProcessedBar   = 0;
ENUM_RSI_ZONE    g_lastZone           = RSI_ZONE_UNKNOWN;
double           g_lastRsiValue       = 0.0;
bool             g_hasLastZone        = false;

//+------------------------------------------------------------------+
//| 返回 RSI 区域名称                                                |
//+------------------------------------------------------------------+
string ZoneName(const ENUM_RSI_ZONE zone)
  {
   switch(zone)
     {
      case RSI_ZONE_OVERSOLD:   return "超卖";
      case RSI_ZONE_NEUTRAL:    return "中性";
      case RSI_ZONE_OVERBOUGHT: return "超买";
      default:                  return "未判断";
     }
  }

//+------------------------------------------------------------------+
//| 根据 RSI 数值判断区域                                            |
//+------------------------------------------------------------------+
ENUM_RSI_ZONE DetermineRsiZone(const double rsiValue)
  {
   if(rsiValue <= InpOversoldLevel)
      return RSI_ZONE_OVERSOLD;
   if(rsiValue >= InpOverboughtLevel)
      return RSI_ZONE_OVERBOUGHT;
   return RSI_ZONE_NEUTRAL;
  }

//+------------------------------------------------------------------+
//| 更新图表状态文字                                                 |
//+------------------------------------------------------------------+
void UpdateChartComment(const datetime barTime,
                        const double rsiValue,
                        const ENUM_RSI_ZONE zone)
  {
   Comment(StringFormat(
              "RSI(%d) 判断\n"
              "品种：%s  周期：%s\n"
              "判断K线：%s\n"
              "RSI：%.2f\n"
              "区域：%s  （超卖<=%.1f，超买>=%.1f）\n"
              "模式：阶段1，仅判断，不执行任何交易操作",
              InpRsiPeriod,
              _Symbol,
              EnumToString(_Period),
              TimeToString(barTime, TIME_DATE | TIME_MINUTES),
              rsiValue,
              ZoneName(zone),
              InpOversoldLevel,
              InpOverboughtLevel));
  }

//+------------------------------------------------------------------+
//| 初始化                                                           |
//+------------------------------------------------------------------+
int OnInit()
  {
   if(InpRsiPeriod <= 0)
     {
      Print("参数错误：RSI 周期必须大于 0。");
      return INIT_PARAMETERS_INCORRECT;
     }
   if(InpOversoldLevel <= 0.0 || InpOverboughtLevel >= 100.0 ||
      InpOversoldLevel >= InpOverboughtLevel)
     {
      Print("参数错误：阈值必须满足 0 < 超卖阈值 < 超买阈值 < 100。");
      return INIT_PARAMETERS_INCORRECT;
     }

   g_rsiHandle = iRSI(_Symbol, PERIOD_CURRENT, InpRsiPeriod, InpAppliedPrice);
   if(g_rsiHandle == INVALID_HANDLE)
     {
      PrintFormat("创建 RSI 句柄失败，错误码=%d", GetLastError());
      return INIT_FAILED;
     }

   g_lastProcessedBar = 0;
   g_lastZone = RSI_ZONE_UNKNOWN;
   g_lastRsiValue = 0.0;
   g_hasLastZone = false;

   PrintFormat("RSI 判断 EA 初始化完成：周期=%d，超卖<=%.1f，超买>=%.1f。当前阶段只判断，不交易。",
               InpRsiPeriod, InpOversoldLevel, InpOverboughtLevel);
   return INIT_SUCCEEDED;
  }

//+------------------------------------------------------------------+
//| 卸载                                                             |
//+------------------------------------------------------------------+
void OnDeinit(const int reason)
  {
   if(g_rsiHandle != INVALID_HANDLE)
     {
      IndicatorRelease(g_rsiHandle);
      g_rsiHandle = INVALID_HANDLE;
     }
   Comment("");
   ChartRedraw();
  }

//+------------------------------------------------------------------+
//| 每个 tick 检查是否出现新的已收盘 K 线                            |
//+------------------------------------------------------------------+
void OnTick()
  {
   datetime barTime[];
   if(CopyTime(_Symbol, PERIOD_CURRENT, 1, 1, barTime) != 1)
      return;

   const datetime closedBarTime = barTime[0];
   if(closedBarTime == g_lastProcessedBar)
      return;

   double rsiValue[];
   if(CopyBuffer(g_rsiHandle, 0, 1, 1, rsiValue) != 1)
      return;

   const double rsi = rsiValue[0];
   if(!MathIsValidNumber(rsi))
      return;

   const ENUM_RSI_ZONE zone = DetermineRsiZone(rsi);

   g_lastProcessedBar = closedBarTime;
   g_lastRsiValue = rsi;
   UpdateChartComment(closedBarTime, rsi, zone);

   if(!g_hasLastZone || zone != g_lastZone)
     {
      PrintFormat("RSI 区域变化：%s -> %s，RSI=%.2f，K线=%s。仅判断，不交易。",
                  ZoneName(g_lastZone),
                  ZoneName(zone),
                  rsi,
                  TimeToString(closedBarTime, TIME_DATE | TIME_MINUTES));
     }

   g_lastZone = zone;
   g_hasLastZone = true;
  }
//+------------------------------------------------------------------+