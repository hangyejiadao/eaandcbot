"""Frozen v1 configuration for the breakout ML pipeline.

Contract rule (design doc §6.1/§8/§9): feature order, label rules, thresholds
and split ratios are part of the frozen model contract. Changing any value
here invalidates previously exported models and scalers and requires
re-running every affected gate.
"""

# --- Breakout structure (design doc §5.2) ---
BREAKOUT_LOOKBACK = 20            # N: channel high/low built from N closed bars
BREAKOUT_MODE = "entity"          # "entity" | "close"
MIN_BREAKOUT_ATR = 0.20           # minimum overshoot in ATR14 units
COOLDOWN_BARS = BREAKOUT_LOOKBACK # channel reset after a valid breakout (anti re-entry)

# --- Trend filters (design doc §5.1; deployment rules, applied before inference) ---
EMA_FAST = 20
EMA_SLOW = 50
ADX_PERIOD = 14
ADX_MIN_TREND = 25

# --- Label rule (design doc §7) ---
FORWARD_WINDOW = 20               # F: closed bars ahead used for labeling
WIN_ATR = 1.0                     # advance >= 1.0 x ATR -> valid breakout
LOSS_ATR = 0.5                    # reverse >= 0.5 x ATR first -> false breakout

# --- Feature sub-windows (design doc §6.2) ---
LINREG_M = 10
RET_STD_M = 10
RANGE_AVG_M = 10
ATR_SLOPE_LAG = 5
CONSOLIDATION_LEN_CLIP = 100

# --- Market-state constants ---
FRIDAY_CLOSE_HOUR_UTC = 21

# --- Time-ordered split (design doc §8) ---
TRAIN_RATIO = 0.70
VALID_RATIO = 0.15
TEST_RATIO = 0.15

# --- Model contract (design doc §9) ---
ONNX_INPUT_NAME = "input"
ONNX_PROB_OUTPUT_NAME = "probabilities"

EPS = 1e-9

FEATURE_ORDER = [
    "close_ema50_dist",    #  1
    "ema20_ema50_dist",    #  2
    "adx_14",              #  3
    "di_diff",             #  4
    "donchian_position",   #  5
    "linreg_slope",        #  6
    "atr_ratio",           #  7
    "ret_std",             #  8
    "range_expansion",     #  9
    "atr_slope",           # 10
    "body_range_ratio",    # 11
    "breakout_atr_margin", # 12
    "consolidation_len",   # 13
    "range_width",         # 14
    "direction",           # 15
    "entity_break",        # 16
    "touch_count",         # 17
    "break_streak",        # 18
    "break_close_loc",     # 19
    "session_hour",        # 20
    "day_of_week",         # 21
    "hours_to_friday_close",  # 22
]

N_FEATURES = len(FEATURE_ORDER)
