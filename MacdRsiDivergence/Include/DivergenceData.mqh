//+------------------------------------------------------------------+
//|                                           DivergenceData.mqh      |
//| 数据层：从 MACD / RSI 句柄读取数值到序列数组                        |
//| 依赖主文件先行声明的全局句柄 g_macdHandle / g_rsiHandle。           |
//+------------------------------------------------------------------+
#ifndef MRDIV_DATA_MQH
#define MRDIV_DATA_MQH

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

#endif
//+------------------------------------------------------------------+
