//+------------------------------------------------------------------+
//|                                                  RiskManager.mqh |
//|      趋势对冲马丁 EA：手数、点差、权限、保证金、回撤与日亏校验       |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026"
#property link      "https://www.mql5.com"

#ifndef __RISK_MANAGER_MQH__
#define __RISK_MANAGER_MQH__

/// @brief 根据品种属性把请求手数规范到 VOLUME_MIN/MAX/STEP 范围内。
/// @param symbol 品种名称。
/// @param volume 请求手数。
/// @return 规范化后的手数（单位：手）。
double NormalizeVolume(const string symbol, const double volume);

/// @brief 由手数步长推导需要保留的小数位。
/// @param step 品种手数步长（SYMBOL_VOLUME_STEP）。
/// @return 小数位数（0..8）。
int VolumeDigits(const double step);

/// @brief 获取品种 1 point 价格（单位：报价货币）。
/// @param symbol 品种名称。
/// @return 1 point 价格。
double GetPoint(const string symbol);

/// @brief 获取当前点差（单位：点）。
/// @param symbol 品种名称。
/// @return 当前点差点数。
long GetSpreadPoints(const string symbol);

/// @brief 检查品种是否允许交易（非禁用、非仅平仓）。
/// @param symbol 品种名称。
/// @param reason 输出：不通过时的原因说明。
/// @return 允许交易返回 true。
bool CheckMarketAccess(const string symbol, string &reason);

/// @brief 检查指定方向是否被品种交易模式允许。
/// @param symbol 品种名称。
/// @param type 待交易方向。
/// @param reason 输出：不通过时的原因说明。
/// @return 方向允许返回 true。
bool CheckDirectionAccess(const string symbol, const ENUM_POSITION_TYPE type, string &reason);

/// @brief 检查点差是否在允许范围内。
/// @param symbol 品种名称。
/// @param maxSpreadPoints 最大点差（点）。
/// @param reason 输出：超限时的原因说明。
/// @return 点差未超限返回 true。
bool CheckSpreadLimit(const string symbol, const int maxSpreadPoints, string &reason);

/// @brief 检查指定方向、手数与价格的开仓是否有足够保证金（含 5% 缓冲）。
/// @param symbol 品种名称。
/// @param type 订单类型（ORDER_TYPE_BUY / ORDER_TYPE_SELL）。
/// @param volume 开仓手数。
/// @param price 开仓参考价。
/// @return 保证金充足返回 true。
bool HasFreeMargin(const string symbol, const ENUM_ORDER_TYPE type, const double volume, const double price);

/// @brief 当前净值相对余额的浮亏比例（%）。
/// @return 浮亏比例；余额无效时返回 0。
double GetFloatingDrawdownPercent();

/// @brief 获取当日已实现盈亏（账户货币），按 magicBase 与 magicBase+1 过滤。
/// @param symbol 品种名称。
/// @param magicBase 主趋势组魔术码。
/// @return 当日已实现盈亏合计（可为负）。
double GetTodayRealizedPnl(const string symbol, const long magicBase);

//+------------------------------------------------------------------+
//| 手数小数位                                                         |
//+------------------------------------------------------------------+
int VolumeDigits(const double step)
  {
   int digits = 0;
   double value = step;
   while(value < 1.0 && digits < 8)
     {
      value *= 10.0;
      digits++;
     }
   return digits;
  }

//+------------------------------------------------------------------+
//| 手数归一化                                                         |
//+------------------------------------------------------------------+
double NormalizeVolume(const string symbol, const double volume)
  {
   double minLot = SymbolInfoDouble(symbol, SYMBOL_VOLUME_MIN);
   double maxLot = SymbolInfoDouble(symbol, SYMBOL_VOLUME_MAX);
   double step   = SymbolInfoDouble(symbol, SYMBOL_VOLUME_STEP);
   if(step <= 0.0)
      step = 0.01;

   double normalized = volume;
   if(normalized < minLot)
      normalized = minLot;
   if(normalized > maxLot)
      normalized = maxLot;

   normalized = MathFloor(normalized / step) * step;
   normalized = NormalizeDouble(normalized, VolumeDigits(step));
   return normalized;
  }

//+------------------------------------------------------------------+
//| 1 point 价格                                                       |
//+------------------------------------------------------------------+
double GetPoint(const string symbol)
  {
   return SymbolInfoDouble(symbol, SYMBOL_POINT);
  }

//+------------------------------------------------------------------+
//| 当前点差                                                           |
//+------------------------------------------------------------------+
long GetSpreadPoints(const string symbol)
  {
   return (long)SymbolInfoInteger(symbol, SYMBOL_SPREAD);
  }

//+------------------------------------------------------------------+
//| 品种市场访问权限                                                    |
//+------------------------------------------------------------------+
bool CheckMarketAccess(const string symbol, string &reason)
  {
   long tradeMode = SymbolInfoInteger(symbol, SYMBOL_TRADE_MODE);
   if(tradeMode == SYMBOL_TRADE_MODE_DISABLED)
     {
      reason = "品种交易被禁用";
      return false;
     }
   if(tradeMode == SYMBOL_TRADE_MODE_CLOSEONLY)
     {
      reason = "品种仅允许平仓";
      return false;
     }
   return true;
  }

//+------------------------------------------------------------------+
//| 方向访问权限                                                        |
//+------------------------------------------------------------------+
bool CheckDirectionAccess(const string symbol, const ENUM_POSITION_TYPE type, string &reason)
  {
   long tradeMode = SymbolInfoInteger(symbol, SYMBOL_TRADE_MODE);
   if(type == POSITION_TYPE_BUY && tradeMode == SYMBOL_TRADE_MODE_SHORTONLY)
     {
      reason = "品种仅允许做空";
      return false;
     }
   if(type == POSITION_TYPE_SELL && tradeMode == SYMBOL_TRADE_MODE_LONGONLY)
     {
      reason = "品种仅允许做多";
      return false;
     }
   return true;
  }

//+------------------------------------------------------------------+
//| 点差上限校验                                                        |
//+------------------------------------------------------------------+
bool CheckSpreadLimit(const string symbol, const int maxSpreadPoints, string &reason)
  {
   long spread = GetSpreadPoints(symbol);
   if(spread > maxSpreadPoints)
     {
      reason = StringFormat("点差超限：当前 %d 点 > 上限 %d 点", (int)spread, maxSpreadPoints);
      return false;
     }
   return true;
  }

//+------------------------------------------------------------------+
//| 保证金校验                                                          |
//+------------------------------------------------------------------+
bool HasFreeMargin(const string symbol, const ENUM_ORDER_TYPE type, const double volume, const double price)
  {
   double margin = 0.0;
   ResetLastError();
   if(!OrderCalcMargin(type, symbol, volume, price, margin))
     {
      PrintFormat("OrderCalcMargin 失败，error=%d", GetLastError());
      return false;
     }

   double freeMargin = AccountInfoDouble(ACCOUNT_MARGIN_FREE);
   return freeMargin >= margin * 1.05;
  }

//+------------------------------------------------------------------+
//| 浮亏比例                                                            |
//+------------------------------------------------------------------+
double GetFloatingDrawdownPercent()
  {
   double balance = AccountInfoDouble(ACCOUNT_BALANCE);
   double equity  = AccountInfoDouble(ACCOUNT_EQUITY);
   if(balance <= 0.0)
      return 0.0;
   return (balance - equity) / balance * 100.0;
  }

//+------------------------------------------------------------------+
//| 当日已实现盈亏                                                      |
//+------------------------------------------------------------------+
double GetTodayRealizedPnl(const string symbol, const long magicBase)
  {
   datetime from = (datetime)(TimeCurrent() - (TimeCurrent() % 86400));
   if(!HistorySelect(from, TimeCurrent() + 1))
      return 0.0;

   double pnl = 0.0;
   int total = HistoryDealsTotal();
   for(int i = 0; i < total; ++i)
     {
      ulong ticket = HistoryDealGetTicket(i);
      if(ticket == 0)
         continue;
      if(HistoryDealGetString(ticket, DEAL_SYMBOL) != symbol)
         continue;

      long magic = HistoryDealGetInteger(ticket, DEAL_MAGIC);
      if(magic != magicBase && magic != magicBase + 1)
         continue;

      long entry = HistoryDealGetInteger(ticket, DEAL_ENTRY);
      if(entry == DEAL_ENTRY_IN)
         continue;

      pnl += HistoryDealGetDouble(ticket, DEAL_PROFIT)
           + HistoryDealGetDouble(ticket, DEAL_SWAP)
           + HistoryDealGetDouble(ticket, DEAL_COMMISSION);
     }
   return pnl;
  }

#endif