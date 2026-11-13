//+------------------------------------------------------------------+
//|                                         DivergenceOutput.mqh      |
//| 输出层：信号落盘（缓冲区）、背离连线绘制与新信号提醒                |
//| 依赖主文件先行声明的缓冲区、OBJECT_PREFIX、提醒去重状态与输入参数。 |
//+------------------------------------------------------------------+
#ifndef MRDIV_OUTPUT_MQH
#define MRDIV_OUTPUT_MQH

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

#endif
//+------------------------------------------------------------------+
