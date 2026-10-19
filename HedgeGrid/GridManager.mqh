//+------------------------------------------------------------------+
//|                                                  GridManager.mqh |
//|                                  Copyright 2026, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026, MetaQuotes Ltd."
#property link      "https://www.mql5.com"

#include <Trade/Trade.mqh>

enum ENUM_GRID_DIRECTION
  {
   GRID_DIRECTION_BUY,
   GRID_DIRECTION_SELL
  };

class CGridManager
  {
private:
   string            m_symbol;
   long              m_magic;
   ENUM_GRID_DIRECTION m_direction;
   double            m_base_lots;
   double            m_multiplier;
   int               m_grid_step_points;
   int               m_take_profit_points;
   int               m_max_orders;
   
   CTrade            m_trade;
   double            m_point;

public:
                     CGridManager();
                    ~CGridManager();
   
   void              Init(string symbol, long magic, ENUM_GRID_DIRECTION direction, 
                          double lots, double multiplier, int step, int tp, int max_orders);
   void              OnTick();

protected:
   int               CountOrders();
   double            GetLastOrderPrice();
   double            CalculateNextLot(int current_orders);
   void              OpenGridOrder(double volume);
  };
//+------------------------------------------------------------------+
//| Constructor                                                      |
//+------------------------------------------------------------------+
CGridManager::CGridManager()
  {
  }
//+------------------------------------------------------------------+
//| Destructor                                                       |
//+------------------------------------------------------------------+
CGridManager::~CGridManager()
  {
  }
//+------------------------------------------------------------------+
//| Initialization                                                   |
//+------------------------------------------------------------------+
void CGridManager::Init(string symbol, long magic, ENUM_GRID_DIRECTION direction, 
                        double lots, double multiplier, int step, int tp, int max_orders)
  {
   m_symbol = symbol;
   m_magic = magic;
   m_direction = direction;
   m_base_lots = lots;
   m_multiplier = multiplier;
   m_grid_step_points = step;
   m_take_profit_points = tp;
   m_max_orders = max_orders;
   
   m_trade.SetExpertMagicNumber(m_magic);
   m_point = SymbolInfoDouble(m_symbol, SYMBOL_POINT);
  }
//+------------------------------------------------------------------+
//| OnTick processing                                                |
//+------------------------------------------------------------------+
void CGridManager::OnTick()
  {
   int total_orders = CountOrders();
   
   // If no orders, open initial order
   if(total_orders == 0)
     {
      OpenGridOrder(m_base_lots);
      return;
     }
   
   // Check if we need to add more grid orders
   if(total_orders < m_max_orders)
     {
      double last_price = GetLastOrderPrice();
      double current_bid = SymbolInfoDouble(m_symbol, SYMBOL_BID);
      double current_ask = SymbolInfoDouble(m_symbol, SYMBOL_ASK);
      double step_size = m_grid_step_points * m_point;
      
      bool signal = false;
      
      if(m_direction == GRID_DIRECTION_BUY)
        {
         // For Buy grid, add position if price drops below last order by step size
         if(current_ask <= (last_price - step_size))
            signal = true;
        }
      else
        {
         // For Sell grid, add position if price rises above last order by step size
         if(current_bid >= (last_price + step_size))
            signal = true;
        }
        
      if(signal)
        {
         double next_lot = CalculateNextLot(total_orders);
         OpenGridOrder(next_lot);
        }
     }
  }
//+------------------------------------------------------------------+
//| Count open orders for this grid                                  |
//+------------------------------------------------------------------+
int CGridManager::CountOrders()
  {
   int count = 0;
   for(int i=PositionsTotal()-1; i>=0; i--)
     {
      string symbol = PositionGetSymbol(i);
      if(symbol == m_symbol && PositionGetInteger(POSITION_MAGIC) == m_magic)
        {
         // Also check direction just to be safe, though magic should separate them
         ENUM_POSITION_TYPE type = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
         if((m_direction == GRID_DIRECTION_BUY && type == POSITION_TYPE_BUY) ||
            (m_direction == GRID_DIRECTION_SELL && type == POSITION_TYPE_SELL))
           {
            count++;
           }
        }
     }
   return count;
  }
//+------------------------------------------------------------------+
//| Get the price of the last opened order                           |
//+------------------------------------------------------------------+
double CGridManager::GetLastOrderPrice()
  {
   double last_price = 0;
   datetime last_time = 0;
   
   for(int i=PositionsTotal()-1; i>=0; i--)
     {
      string symbol = PositionGetSymbol(i);
      if(symbol == m_symbol && PositionGetInteger(POSITION_MAGIC) == m_magic)
        {
         ENUM_POSITION_TYPE type = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
         if((m_direction == GRID_DIRECTION_BUY && type == POSITION_TYPE_BUY) ||
            (m_direction == GRID_DIRECTION_SELL && type == POSITION_TYPE_SELL))
           {
            // We find the order with the furthest price from entry? 
            // Actually for simple grid, usually the last opened one is the worst price one.
            // Let's find the one with the lowest price for Buy (since we add on drop), 
            // and highest price for Sell (since we add on rise).
            double price = PositionGetDouble(POSITION_PRICE_OPEN);
            
            if(last_price == 0) 
              {
               last_price = price;
              }
            else
              {
               if(m_direction == GRID_DIRECTION_BUY)
                 {
                  if(price < last_price) last_price = price;
                 }
               else
                 {
                  if(price > last_price) last_price = price;
                 }
              }
           }
        }
     }
   return last_price;
  }
//+------------------------------------------------------------------+
//| Calculate next lot size                                          |
//+------------------------------------------------------------------+
double CGridManager::CalculateNextLot(int current_orders)
  {
   double lot = m_base_lots * MathPow(m_multiplier, current_orders);
   // Normalize lot based on symbol requirements
   double min_lot = SymbolInfoDouble(m_symbol, SYMBOL_VOLUME_MIN);
   double max_lot = SymbolInfoDouble(m_symbol, SYMBOL_VOLUME_MAX);
   double step_lot = SymbolInfoDouble(m_symbol, SYMBOL_VOLUME_STEP);
   
   lot = MathMax(lot, min_lot);
   lot = MathMin(lot, max_lot);
   
   // Round to step
   lot = MathFloor(lot / step_lot) * step_lot;
   
   return lot;
  }
//+------------------------------------------------------------------+
//| Open a grid order                                                |
//+------------------------------------------------------------------+
void CGridManager::OpenGridOrder(double volume)
  {
   double price = 0;
   double sl = 0; // No SL for grid usually
   double tp = 0;
   
   double bid = SymbolInfoDouble(m_symbol, SYMBOL_BID);
   double ask = SymbolInfoDouble(m_symbol, SYMBOL_ASK);
   
   if(m_direction == GRID_DIRECTION_BUY)
     {
      price = ask;
      if(m_take_profit_points > 0)
         tp = price + m_take_profit_points * m_point;
         
      m_trade.Buy(volume, m_symbol, price, sl, tp, "Grid Buy");
     }
   else
     {
      price = bid;
      if(m_take_profit_points > 0)
         tp = price - m_take_profit_points * m_point;
         
      m_trade.Sell(volume, m_symbol, price, sl, tp, "Grid Sell");
     }
  }
