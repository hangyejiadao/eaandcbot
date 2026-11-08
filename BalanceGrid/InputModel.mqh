//+------------------------------------------------------------------+
//|                                                  InputModel.mqh   |
//|                                BalanceGrid EA 输入参数模型          |
//+------------------------------------------------------------------+
#property copyright "Copyright 2025"
#property version   "1.00"

#include <Arrays\ArrayDouble.mqh>

/// @brief 仓位状态枚举
/// @note EMPTY=空仓，BALANCED=多空对等满仓，SHORT_PARTIAL=空单已减半，
///       LONG_PARTIAL=多单已减半，PENDING_ENTRY=等待首次入场价格触及
enum ENUM_GRID_STATE
  {
   EMPTY = 0,          ///< 空仓
   BALANCED,           ///< 多空对等满仓
   SHORT_PARTIAL,      ///< 空单已平一半（等待价格回 4000 补回空单）
   LONG_PARTIAL        ///< 多单已平一半（等待价格回 4000 补回多单）
  };

/// @brief BalanceGrid EA 输入参数封装
/// @note 所有字段通过 Init() 方法从 input 变量赋值，单位为点数/手数/价格。
class BalanceGridInput
  {
public:
   double            CenterPrice;         ///< 双向开仓中心价格（如 4000）
   double            LotSize;             ///< 多/空单边开仓手数
   int               RangePoints;         ///< 震荡区间单边距离（点数），默认 10
   int               StopLossPoints;      ///< 紧急止损单边距离（点数），默认 20
   ulong             Magic;               ///< EA 魔术码
   int               Slippage;            ///< 滑点（点数）
   string            SymbolName;          ///< 交易品种
   double            Rate;

   /// @brief 从 input 变量初始化参数模型
   void              Init(double center, double lots, int range, int stopLoss, ulong magic, int slip)
     {
      CenterPrice    = center;
      LotSize        = lots;
      RangePoints    = range;
      StopLossPoints = stopLoss;
      Magic          = magic;
      Slippage       = slip;
      SymbolName     = _Symbol;
      double _point=Point();
      Rate=CalcAbsProfit(Symbol(),1,1) *GetPipSize(Symbol());
     
     }

   /// @brief 获取多头止损价格（中心价 + 止损点数）
   double            LongStopPrice() const   { return CenterPrice + StopLossPoints * Rate ; }

   /// @brief 获取空头止损价格（中心价 - 止损点数）
   double            ShortStopPrice() const  { return CenterPrice - StopLossPoints *Rate ; }

   /// @brief 获取多头减仓触发价格（中心价 + 震荡点数）
   double            LongReducePrice() const { return CenterPrice + RangePoints * Rate ; }

   /// @brief 获取空头减仓触发价格（中心价 - 震荡点数）
   double            ShortReducePrice() const { return CenterPrice - RangePoints *Rate; }

   /// @brief 获取品种 1 点的价格单位
   double            Point() const
     {
      double p = SymbolInfoDouble(SymbolName, SYMBOL_POINT);
      return (p > 0) ? p : 0.00001;
     }





   //--- 核心计算：绝对 pip 差与绝对盈亏金额
   double            CalcAbsProfit(string symbol,double price_a,double price_b,double lots,
                        double &pip_diff)  // pip_diff 通过引用返回
     {
      // 1) pip 大小
      double pip_size = GetPipSize(symbol);

      // 2) pip 差（绝对值）
      pip_diff = MathAbs(price_b-price_a)/pip_size;

      // 3) 每 tick 的价值（账户货币）
      double tick_value = SymbolInfoDouble(symbol,SYMBOL_TRADE_TICK_VALUE);
      double tick_size  = SymbolInfoDouble(symbol,SYMBOL_TRADE_TICK_SIZE);

      // 4) 每 pip 的价值（1 手）
      double pip_value_per_lot = (pip_size/tick_size)*tick_value;

      // 5) 绝对盈亏金额
      return(pip_diff * pip_value_per_lot * lots);
     }
   //+------------------------------------------------------------------+
   //|                                                                  |
   //+------------------------------------------------------------------+
   double            CalcAbsProfit(string symbol,double pipdiff,double lots)   // pip_diff 通过引用返回
     {
      // 1) pip 大小
      double pip_size = GetPipSize(symbol);

      // 2) pip 差（绝对值）
      double   pip_diff = MathAbs(pipdiff)/pip_size;

      // 3) 每 tick 的价值（账户货币）
      double tick_value = SymbolInfoDouble(symbol,SYMBOL_TRADE_TICK_VALUE);
      double tick_size  = SymbolInfoDouble(symbol,SYMBOL_TRADE_TICK_SIZE);

      // 4) 每 pip 的价值（1 手）
      double pip_value_per_lot = (pip_size/tick_size)*tick_value;

      // 5) 绝对盈亏金额
      return(pip_diff * pip_value_per_lot * lots);
     }
  };
//+------------------------------------------------------------------+
double GetPipSize(string symbol)
  {
   double poi-nt  = SymbolInfoDouble(symbol,SYMBOL_POINT);
   int    digits = (int)SymbolInfoInteger(symbol,SYMBOL_DIGITS);

// 5 位或 3 位小数的品种：1 pip = 10 points
   if(digits==5 || digits==3)
      return(point*10.0);
// 4 位或 2 位小数的品种：1 pip = 1 point
   return(point);
  }
//+------------------------------------------------------------------+
