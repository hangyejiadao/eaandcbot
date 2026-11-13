//+-------------------------------------------------------------------+
//| PatchTST_Expert.mq5 - Advanced Trading Bot with PatchTST Network  |
//| Uses state-of-the-art Patch Time Series Transformer architecture  |
//+-------------------------------------------------------------------+
#property copyright "2025"
#property link      ""
#property version   "1.00"
#property strict

//=== INPUT PARAMETERS (MUST BE BEFORE INCLUDE) ===
input group "=== Trading Settings ==="
input double   LotSize = 0.01;           // Position size
input int      StopLoss = 500;           // Stop Loss in points
input int      TakeProfit = 1000;        // Take Profit in points
input double   MinConfidence = 0.75;     // Minimum AI confidence to trade (more strict)
input double   MaxConfidence = 0.25;     // Maximum AI confidence for shorts (more strict)

input group "=== AI Training Settings ==="
input bool     EnableTraining = true;    // Enable AI training on start
input int      TrainingEpochs = 5;       // Training epochs
input int      TrainingBars = 5000;      // Historical bars for training
input bool     ContinuousLearning = true; // Retrain periodically
input int      RetrainHours = 24;        // Retrain every N hours

input group "=== Risk Management ==="
input double   MaxRiskPercent = 2.0;     // Max risk per trade (% of balance)
input int      MaxPositions = 1;         // Maximum open positions
input bool     UseTrailingStop = true;   // Enable trailing stop
input int      TrailingDistance = 300;   // Trailing stop distance

input group "=== Advanced Settings ==="
input bool     ShowDebugInfo = true;     // Show debug information
input int      MagicNumber = 12345;      // EA Magic Number
input string   TradeComment = "PatchTST"; // Trade comment

// Include AFTER input parameters
#include "PatchTST.mqh"

//=== GLOBAL VARIABLES ===
datetime g_last_retrain_time = 0;
datetime g_last_signal_time = 0;
double   g_last_prediction = 0.5;
bool     g_net_initialized = false;
datetime g_last_bar_time = 0;

//=== NEW BAR CHECK ===
bool IsNewBar() {
    datetime current_bar_time = iTime(Symbol(), Period(), 0);
    
    if(current_bar_time != g_last_bar_time) {
        g_last_bar_time = current_bar_time;
        return true;
    }
    
    return false;
}

//=== EXPERT INITIALIZATION ===
int OnInit() {
    Print("=== PATCHTST EXPERT STARTING ===");
    Print("Initializing Patch Time Series Transformer Network...");
    
    // Initialize the PatchTST neural network
    InitPatchTST();
    g_net_initialized = true;
    
    // Initial training if enabled
    if(EnableTraining) {
        Print("Starting initial AI training...");
        TrainPatchTST(Symbol(), Period(), TrainingBars);
        g_last_retrain_time = TimeCurrent();
        Print("Initial training completed!");
    }
    
    Print("=== PATCHTST EXPERT READY ===");
    Print("Trading with state-of-the-art PatchTST architecture");
    Print("Features: Price + Volume with Patch-based Transformer");
    Print("Minimum confidence for longs: ", DoubleToString(MinConfidence, 2));
    Print("Maximum confidence for shorts: ", DoubleToString(MaxConfidence, 2));
    
    return INIT_SUCCEEDED;
}

//=== EXPERT DEINITIALIZATION ===
void OnDeinit(const int reason) {
    Print("PatchTST Expert stopped. Reason: ", reason);
}

//=== MAIN TRADING LOGIC ===
void OnTick() {
    if(!g_net_initialized) return;
        
    // Check for new bar
    if(!IsNewBar()) {
        if(UseTrailingStop) {
            UpdateTrailingStops();
        }
        return;
    }
    
    // Check for retraining
    if(ContinuousLearning && ShouldRetrain()) {
        PerformRetraining();
    }
    
    // Get AI prediction
    double prediction = GetPatchTSTPrediction();
    if(prediction < 0) return;
    
    g_last_prediction = prediction;
    
    // Risk management check
    if(!RiskManagementCheck()) return;
    
    // Trading logic based on AI confidence
    ProcessTradingSignals(prediction);
    
    // Update trailing stops
    if(UseTrailingStop) {
        UpdateTrailingStops();
    }
    
    // Display info
    if(ShowDebugInfo) {
        DisplayAIInfo(prediction);
    }
}

//=== PATCHTST AI PREDICTION FUNCTION ===
double GetPatchTSTPrediction() {
    if(ShowDebugInfo) Print("Getting PatchTST prediction...");
    
    // Get historical data
    MqlRates rates[];
    ArraySetAsSeries(rates, true);
    
    int needed_bars = 200;
    int copied = CopyRates(Symbol(), Period(), 0, needed_bars, rates);
    
    if(copied < needed_bars) {
        if(ShowDebugInfo) Print("WARNING: Copied only ", copied, " bars, needed ", needed_bars);
        if(copied < 50) {
            Print("ERROR: Too few bars for prediction: ", copied);
            return -1;
        }
        needed_bars = copied; // Use what we have
    }
    
    // Prepare input data with improved normalization
    double input_data[];
    ArrayResize(input_data, needed_bars * 2);
    
    // Calculate ATR for better normalization
    double atr_sum = 0.0;
    int atr_count = 0;
    for(int i = 1; i < MathMin(15, needed_bars); i++) {
        if(i < ArraySize(rates)) {
            double high_low = rates[i].high - rates[i].low;
            double high_prev_close = MathAbs(rates[i].high - rates[i-1].close);
            double low_prev_close = MathAbs(rates[i].low - rates[i-1].close);
            atr_sum += MathMax(high_low, MathMax(high_prev_close, low_prev_close));
            atr_count++;
        }
    }
    double atr = (atr_count > 0) ? atr_sum / atr_count : 0.0001;
    double atr_ratio = atr / rates[0].close; // ATR as a percentage of the price
    
    if(ShowDebugInfo && needed_bars % 50 == 0) {
        Print("ATR: ", DoubleToString(atr, 5), " (", DoubleToString(atr_ratio * 100, 3), "% of price)");
    }
    
    for(int i = 0; i < needed_bars; i++) {
        if(i < ArraySize(rates) - 1) {
            // Improved price normalization
            double price_change = (rates[i].close - rates[i].open) / rates[i].open;
            
            // Normalize by volatility (ATR)
            if(atr_ratio > 0) {
                price_change = price_change / (atr_ratio * 2.0); // Divide by twice the ATR
            }
            
            // Volume with logarithmic normalization
            double vol_ratio = 0.0;
            if(rates[i].tick_volume > 0) {
                // Compare with previous bars for context
                double avg_volume = rates[i].tick_volume;
                if(i < ArraySize(rates) - 10) {
                    double vol_sum = 0.0;
                    for(int j = i; j < i + 10 && j < ArraySize(rates); j++) {
                        vol_sum += rates[j].tick_volume;
                    }
                    avg_volume = vol_sum / 10.0;
                }
                vol_ratio = (avg_volume > 0) ? rates[i].tick_volume / avg_volume - 1.0 : 0.0;
            }
            
            // Limit the values
            input_data[i * 2] = MathMax(-3.0, MathMin(3.0, price_change * 1000.0));
            input_data[i * 2 + 1] = MathMax(-2.0, MathMin(2.0, vol_ratio));
            
        } else {
            input_data[i * 2] = 0.0;
            input_data[i * 2 + 1] = 0.0;
        }
    }
    
    // Debug info for the first few values
    if(ShowDebugInfo && TimeCurrent() % 300 == 0) { // Every 5 minutes
        Print("Input sample - Price changes: [", 
              DoubleToString(input_data[0], 3), ", ", 
              DoubleToString(input_data[2], 3), ", ", 
              DoubleToString(input_data[4], 3), "]");
        Print("Input sample - Volume ratios: [", 
              DoubleToString(input_data[1], 3), ", ", 
              DoubleToString(input_data[3], 3), ", ", 
              DoubleToString(input_data[5], 3), "]");
    }
    
    // Get prediction from PatchTST
    double prediction = PredictPatchTST(input_data);
    
    // Validation check
    if(prediction < 0 || prediction > 1) {
        if(ShowDebugInfo) Print("WARNING: Invalid prediction value: ", DoubleToString(prediction, 4));
        prediction = MathMax(0.0, MathMin(1.0, prediction)); // Clamp to [0,1]
    }
    
    if(ShowDebugInfo) {
        Print("PatchTST raw prediction: ", DoubleToString(prediction, 4));
        
        // Show the interpretation
        string interpretation = "";
        if(prediction >= 0.75) interpretation = "STRONG BUY";
        else if(prediction >= 0.55) interpretation = "WEAK BUY";
        else if(prediction >= 0.45) interpretation = "NEUTRAL";
        else if(prediction >= 0.25) interpretation = "WEAK SELL";
        else interpretation = "STRONG SELL";
        
        Print("Interpretation: ", interpretation, " (", DoubleToString(prediction * 100, 1), "%)");
    }
    
    return prediction;
}

//=== TRADING SIGNALS PROCESSING ===
void ProcessTradingSignals(double prediction) {
    // Avoid too frequent trades
    if(TimeCurrent() - g_last_signal_time < PeriodSeconds(Period()) * 3) return;
    
    int positions = CountPositions();
    
    // Debug information about the current forecast
    if(ShowDebugInfo) {
        Print("Current prediction: ", DoubleToString(prediction, 4), 
              " | MinConf: ", DoubleToString(MinConfidence, 2),
              " | MaxConf: ", DoubleToString(MaxConfidence, 2),
              " | Positions: ", positions);
    }
    
    // Check signals only when there are no positions
    if(positions == 0) {
        
        // BULLISH signal: prediction >= MinConfidence (e.g. >= 0.75)
        if(prediction >= MinConfidence) {
            if(OpenPosition(ORDER_TYPE_BUY, prediction)) {
                g_last_signal_time = TimeCurrent();
                Print("LONG OPENED: Confidence ", DoubleToString(prediction * 100, 1), "%");
            }
        }
        // BEARISH signal: prediction <= MaxConfidence (e.g. <= 0.25) 
        else if(prediction <= MaxConfidence) {
            if(OpenPosition(ORDER_TYPE_SELL, prediction)) {
                g_last_signal_time = TimeCurrent();
                Print("SHORT OPENED: Confidence ", DoubleToString((1.0 - prediction) * 100, 1), "%");
            }
        }
        // Neutral zone
        else {
            if(ShowDebugInfo) {
                if(prediction > 0.5) {
                    Print("Bullish but not strong enough: ", DoubleToString(prediction * 100, 1), 
                          "% (need >=", DoubleToString(MinConfidence * 100, 1), "%)");
                } else {
                    Print("Bearish but not strong enough: ", DoubleToString(prediction * 100, 1), 
                          "% (need <=", DoubleToString(MaxConfidence * 100, 1), "%)");
                }
            }
        }
    }
    // If there are open positions, check for closing signals
    else {
        CheckExitSignals(prediction);
    }
}

//=== FIXED OUTPUT CHECK FUNCTION ===
void CheckExitSignals(double prediction) {
    for(int i = 0; i < PositionsTotal(); i++) {
        if(PositionGetTicket(i) > 0) {
            if(PositionGetString(POSITION_SYMBOL) == Symbol() && 
               PositionGetInteger(POSITION_MAGIC) == MagicNumber) {
                
                ENUM_POSITION_TYPE pos_type = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
                ulong ticket = PositionGetTicket(i);
                
                bool should_exit = false;
                string exit_reason = "";
                
                // Close a LONG position in case of a strong bearish signal
                if(pos_type == POSITION_TYPE_BUY && prediction <= MaxConfidence) {
                    should_exit = true;
                    exit_reason = "PatchTST turned strongly bearish (" + DoubleToString(prediction, 3) + ")";
                }
                // Close a SHORT position with a strong bullish signal  
                else if(pos_type == POSITION_TYPE_SELL && prediction >= MinConfidence) {
                    should_exit = true;
                    exit_reason = "PatchTST turned strongly bullish (" + DoubleToString(prediction, 3) + ")";
                }
                
                if(should_exit) {
                    ClosePosition(ticket, exit_reason);
                }
            }
        }
    }
}

//=== POSITION MANAGEMENT ===
bool OpenPosition(ENUM_ORDER_TYPE order_type, double confidence) {
    double price = (order_type == ORDER_TYPE_BUY) ? SymbolInfoDouble(Symbol(), SYMBOL_ASK) 
                                                  : SymbolInfoDouble(Symbol(), SYMBOL_BID);
    
    // Calculate position size based on risk
    double lot_size = CalculatePositionSize();
    if(lot_size <= 0) return false;
    
    // Calculate SL and TP
    double sl = 0, tp = 0;
    if(StopLoss > 0) {
        sl = (order_type == ORDER_TYPE_BUY) ? price - StopLoss * Point() 
                                            : price + StopLoss * Point();
    }
    if(TakeProfit > 0) {
        tp = (order_type == ORDER_TYPE_BUY) ? price + TakeProfit * Point() 
                                            : price - TakeProfit * Point();
    }
    
    // Prepare trade request
    MqlTradeRequest request = {};
    MqlTradeResult result = {};
    
    request.action = TRADE_ACTION_DEAL;
    request.symbol = Symbol();
    request.volume = lot_size;
    request.type = order_type;
    request.price = price;
    request.sl = sl;
    request.tp = tp;
    request.magic = MagicNumber;
    request.comment = TradeComment + ":Conf=" + DoubleToString(confidence, 3);
    
    bool success = OrderSend(request, result);
    
    if(success) {
        Print("✅ PatchTST position opened: ", EnumToString(order_type), 
              " | Size: ", DoubleToString(lot_size, 2),
              " | Price: ", DoubleToString(price, Digits()),
              " | AI Confidence: ", DoubleToString(confidence * 100, 1), "%");
    } else {
        Print("❌ Failed to open position: ", result.comment);
    }
    
    return success;
}

//=== POSITION SIZE CALCULATION ===
double CalculatePositionSize() {
    double balance = AccountInfoDouble(ACCOUNT_BALANCE);
    double risk_amount = balance * MaxRiskPercent / 100.0;
    
    double tick_value = SymbolInfoDouble(Symbol(), SYMBOL_TRADE_TICK_VALUE);
    double tick_size = SymbolInfoDouble(Symbol(), SYMBOL_TRADE_TICK_SIZE);
    
    if(tick_value == 0 || tick_size == 0 || StopLoss == 0) return LotSize;
    
    double sl_amount = StopLoss * Point() / tick_size * tick_value;
    double calculated_lot = risk_amount / sl_amount;
    
    // Apply limits
    double min_lot = SymbolInfoDouble(Symbol(), SYMBOL_VOLUME_MIN);
    double max_lot = SymbolInfoDouble(Symbol(), SYMBOL_VOLUME_MAX);
    double lot_step = SymbolInfoDouble(Symbol(), SYMBOL_VOLUME_STEP);
    
    calculated_lot = MathMax(min_lot, MathMin(max_lot, calculated_lot));
    calculated_lot = MathFloor(calculated_lot / lot_step) * lot_step;
    
    return calculated_lot;
}

//=== COUNT POSITIONS ===
int CountPositions() {
    int count = 0;
    for(int i = 0; i < PositionsTotal(); i++) {
        if(PositionGetTicket(i) > 0) {
            if(PositionGetString(POSITION_SYMBOL) == Symbol() && 
               PositionGetInteger(POSITION_MAGIC) == MagicNumber) {
                count++;
            }
        }
    }
    return count;
}



//=== CLOSE POSITION ===
bool ClosePosition(ulong ticket, string reason) {
    MqlTradeRequest request = {};
    MqlTradeResult result = {};
    
    if(!PositionSelectByTicket(ticket)) return false;
    
    request.action = TRADE_ACTION_DEAL;
    request.symbol = PositionGetString(POSITION_SYMBOL);
    request.volume = PositionGetDouble(POSITION_VOLUME);
    request.type = (PositionGetInteger(POSITION_TYPE) == POSITION_TYPE_BUY) ? ORDER_TYPE_SELL : ORDER_TYPE_BUY;
    request.price = (request.type == ORDER_TYPE_SELL) ? SymbolInfoDouble(Symbol(), SYMBOL_BID) 
                                                      : SymbolInfoDouble(Symbol(), SYMBOL_ASK);
    request.magic = MagicNumber;
    request.comment = reason;
    
    bool success = OrderSend(request, result);
    
    if(success) {
        Print("🔄 PatchTST position closed: ", reason);
    }
    
    return success;
}

//=== TRAILING STOP UPDATE ===
void UpdateTrailingStops() {
    for(int i = 0; i < PositionsTotal(); i++) {
        if(PositionGetTicket(i) > 0) {
            if(PositionGetString(POSITION_SYMBOL) == Symbol() && 
               PositionGetInteger(POSITION_MAGIC) == MagicNumber) {
                
                double current_sl = PositionGetDouble(POSITION_SL);
                double open_price = PositionGetDouble(POSITION_PRICE_OPEN);
                ENUM_POSITION_TYPE pos_type = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
                
                double current_price = (pos_type == POSITION_TYPE_BUY) ? SymbolInfoDouble(Symbol(), SYMBOL_BID)
                                                                       : SymbolInfoDouble(Symbol(), SYMBOL_ASK);
                
                double new_sl = 0;
                bool should_modify = false;
                
                if(pos_type == POSITION_TYPE_BUY) {
                    new_sl = current_price - TrailingDistance * Point();
                    if(new_sl > current_sl + Point() && new_sl > open_price) {
                        should_modify = true;
                    }
                } else {
                    new_sl = current_price + TrailingDistance * Point();
                    if((current_sl == 0 || new_sl < current_sl - Point()) && new_sl < open_price) {
                        should_modify = true;
                    }
                }
                
                if(should_modify) {
                    ModifyPosition(PositionGetTicket(i), new_sl, PositionGetDouble(POSITION_TP));
                }
            }
        }
    }
}

//=== MODIFY POSITION ===
bool ModifyPosition(ulong ticket, double sl, double tp) {
    MqlTradeRequest request = {};
    MqlTradeResult result = {};
    
    request.action = TRADE_ACTION_SLTP;
    request.position = ticket;
    request.sl = sl;
    request.tp = tp;
    
    return OrderSend(request, result);
}

//=== RETRAINING LOGIC ===
bool ShouldRetrain() {
    return (TimeCurrent() - g_last_retrain_time) >= RetrainHours * 3600;
}

void PerformRetraining() {
    Print("🔄 Starting PatchTST retraining...");
    TrainPatchTST(Symbol(), Period(), TrainingBars);
    g_last_retrain_time = TimeCurrent();
    Print("✅ PatchTST retraining completed!");
}

//=== RISK MANAGEMENT ===
bool RiskManagementCheck() {
    // Check max positions
    if(CountPositions() >= MaxPositions) return false;
    
    // Check account equity
    double equity = AccountInfoDouble(ACCOUNT_EQUITY);
    double balance = AccountInfoDouble(ACCOUNT_BALANCE);
    
    if(equity < balance * 0.7) { // 30% drawdown limit
        Print("⚠️ High drawdown detected, stopping trading");
        return false;
    }
    
    return true;
}

//=== DISPLAY AI INFO ===
 //=== IMPROVED DEBUGGING INFORMATION ===
void DisplayAIInfo(double prediction) {
    static datetime last_display = 0;
    if(TimeCurrent() - last_display < 30) return; // Update every 30 seconds
    
    last_display = TimeCurrent();
    
    string info = StringFormat("PatchTST: %.1f%% | ", prediction * 100);
    
    // Determine the status
    if(prediction >= MinConfidence) {
        info += "STRONG BUY SIGNAL";
    } else if(prediction <= MaxConfidence) {
        info += "STRONG SELL SIGNAL"; 
    } else if(prediction > 0.55) {
        info += "Weak Bullish";
    } else if(prediction < 0.45) {
        info += "Weak Bearish";
    } else {
        info += "Neutral";
    }
    
    info += StringFormat(" | Pos: %d", CountPositions());
    info += StringFormat(" | Time: %s", TimeToString(TimeCurrent(), TIME_MINUTES));
    info += StringFormat("\nThresholds: BUY >= %.0f%%, SELL <= %.0f%%", 
                        MinConfidence * 100, MaxConfidence * 100);
    
    Comment(info);
}