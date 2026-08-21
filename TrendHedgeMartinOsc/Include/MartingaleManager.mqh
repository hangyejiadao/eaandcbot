//+------------------------------------------------------------------+
//|                                             MartingaleManager.mqh |
//|     趋势对冲马丁 EA：马丁加仓计划、间距列表解析与手数计算             |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026"
#property link      "https://www.mql5.com"

#ifndef __MARTINGALE_MANAGER_MQH__
#define __MARTINGALE_MANAGER_MQH__

#include "RiskManager.mqh"

/// @brief 把以空格分隔的点数/数值列表解析为 double 数组。
/// @param text 待解析文本，例如 "300 450 600 800"。
/// @param values 输出：解析得到的非负数值数组（函数会先清空）。
/// @return 解析出至少一个有效值时返回 true；全为空或含非法值返回 false。
bool ParsePointList(const string text, double &values[])
  {
   ArrayResize(values, 0);
   string parts[];
   int count = StringSplit(text, ' ', parts);
   for(int i = 0; i < count; ++i)
     {
      string part = parts[i];
      StringTrimLeft(part);
      StringTrimRight(part);
      if(part == "")
         continue;

      double value = StringToDouble(part);
      if(!MathIsValidNumber(value) || value <= 0.0)
         return false;

      int n = ArraySize(values);
      ArrayResize(values, n + 1);
      values[n] = value;
     }
   return ArraySize(values) > 0;
  }

/// @brief 马丁加仓管理器：只负责计算加仓条件与手数，不直接下单。
class CMartingaleManager
  {
private:
   string            m_symbol;            ///< 品种名称
   double            m_baseLot;           ///< 首单手数（单位：手）
   double            m_multiplier;        ///< 加仓倍数
   double            m_maxLotPerOrder;    ///< 单笔最大手数（单位：手）
   double            m_maxTotalLots;      ///< 同向总手数上限（单位：手）
   int               m_maxOrders;         ///< 同向最大单数
   double            m_stepPoints[];      ///< 加仓间距列表（单位：点）

public:
   /// @brief 初始化马丁参数并解析间距列表。
   /// @param symbol 品种名称。
   /// @param baseLot 首单手数。
   /// @param multiplier 加仓倍数。
   /// @param stepListText 加仓间距点数列文本。
   /// @param maxOrders 同向最大单数。
   /// @param maxLotPerOrder 单笔最大手数。
   /// @param maxTotalLots 同向总手数上限。
   /// @return 参数与间距列表均有效时返回 true。
   bool              Init(const string symbol,
                          const double baseLot,
                          const double multiplier,
                          const string stepListText,
                          const int maxOrders,
                          const double maxLotPerOrder,
                          const double maxTotalLots);

   /// @brief 取指定加仓序号对应的间距点数；越界取列表最后一个值。
   /// @param stepIndex 加仓序号（0 表示第一次加仓）。
   /// @return 间距点数；列表为空时返回 0。
   double            GetStepPoints(const int stepIndex) const;

   /// @brief 计算下一次加仓应开的手数。
   /// @param currentCount 当前同向持仓数量（首单为 1，加仓前为 N）。
   /// @return 规范化后的下一单手数。
   double            GetNextLot(const int currentCount) const;

   /// @brief 判断是否达到可加仓的价格距离。
   /// @param type 同向持仓方向（POSITION_TYPE_BUY / POSITION_TYPE_SELL）。
   /// @param count 当前同向持仓数量。
   /// @param farthestPrice 同向组最远开仓价。
   /// @param currentPrice 当前参考价（多单比较 Ask，空单比较 Bid）。
   /// @return 价格已逆势走满对应间距时返回 true。
   bool              ShouldAdd(const ENUM_POSITION_TYPE type,
                               const int count,
                               const double farthestPrice,
                               const double currentPrice) const;

   /// @brief 判断加仓后总手数是否仍在同向总手数上限内。
   /// @param newLot 拟加仓手数。
   /// @param currentTotalLots 当前同向总手数。
   /// @return 未超限返回 true。
   bool              IsVolumeAllowed(const double newLot, const double currentTotalLots) const;

   /// @brief 判断同向持仓数是否已达到上限。
   /// @param count 当前同向持仓数量。
   /// @return 未达上限返回 true。
   bool              IsBelowMaxOrders(const int count) const;
  };

//+------------------------------------------------------------------+
//| 初始化                                                             |
//+------------------------------------------------------------------+
bool CMartingaleManager::Init(const string symbol,
                              const double baseLot,
                              const double multiplier,
                              const string stepListText,
                              const int maxOrders,
                              const double maxLotPerOrder,
                              const double maxTotalLots)
  {
   if(symbol == "" || baseLot <= 0.0 || multiplier <= 0.0 || maxOrders <= 0 || maxLotPerOrder <= 0.0 || maxTotalLots <= 0.0)
      return false;

   if(!ParsePointList(stepListText, m_stepPoints))
      return false;

   m_symbol          = symbol;
   m_baseLot         = baseLot;
   m_multiplier      = multiplier;
   m_maxLotPerOrder  = maxLotPerOrder;
   m_maxTotalLots    = maxTotalLots;
   m_maxOrders       = maxOrders;
   return true;
  }

//+------------------------------------------------------------------+
//| 取间距点数                                                         |
//+------------------------------------------------------------------+
double CMartingaleManager::GetStepPoints(const int stepIndex) const
  {
   int count = ArraySize(m_stepPoints);
   if(count == 0)
      return 0.0;

   int index = stepIndex;
   if(index < 0)
      index = 0;
   if(index >= count)
      index = count - 1;
   return m_stepPoints[index];
  }

//+------------------------------------------------------------------+
//| 计算下一单手数                                                      |
//+------------------------------------------------------------------+
double CMartingaleManager::GetNextLot(const int currentCount) const
  {
   int exponent = currentCount;
   if(exponent < 0)
      exponent = 0;

   double lot = m_baseLot * MathPow(m_multiplier, exponent);
   if(lot > m_maxLotPerOrder)
      lot = m_maxLotPerOrder;
   return NormalizeVolume(m_symbol, lot);
  }

//+------------------------------------------------------------------+
//| 是否达到加仓距离                                                    |
//+------------------------------------------------------------------+
bool CMartingaleManager::ShouldAdd(const ENUM_POSITION_TYPE type,
                                   const int count,
                                   const double farthestPrice,
                                   const double currentPrice) const
  {
   if(count <= 0 || count >= m_maxOrders)
      return false;
   if(farthestPrice <= 0.0 || currentPrice <= 0.0)
      return false;

   // 加仓序 = 当前持仓数 - 1：首单后第一次加仓取列表第 1 个间距
   double step = GetStepPoints(count - 1) * GetPoint(m_symbol);
   if(step <= 0.0)
      return false;

   if(type == POSITION_TYPE_BUY)
      return currentPrice <= farthestPrice - step;
   if(type == POSITION_TYPE_SELL)
      return currentPrice >= farthestPrice + step;
   return false;
  }

//+------------------------------------------------------------------+
//| 加仓后总手数是否超限                                                 |
//+------------------------------------------------------------------+
bool CMartingaleManager::IsVolumeAllowed(const double newLot, const double currentTotalLots) const
  {
   double total = currentTotalLots + NormalizeVolume(m_symbol, newLot);
   return total <= m_maxTotalLots + 1e-9;
  }

//+------------------------------------------------------------------+
//| 是否未达最大单数                                                    |
//+------------------------------------------------------------------+
bool CMartingaleManager::IsBelowMaxOrders(const int count) const
  {
   return count < m_maxOrders;
  }

#endif