"""冻结模型契约。

特征顺序、标签窗口、阈值与数据切分是 Python/C# 双端合同；修改任一常量都会
使既有 model.onnx 与 scaler.json 失效，必须重训并重新做一致性验证。
"""

FEATURE_ORDER = [
    "body_range_ratio", "upper_wick_ratio", "lower_wick_ratio",
    "return_1", "return_3", "distance_high20_atr", "distance_low20_atr",
    "ema20_dist_atr", "rsi14", "macd_atr", "macd_signal_atr",
    "macd_hist_atr", "atr14_close", "atr_change5", "bb_position",
    "bb_width", "volume_ratio20", "volume_change5", "obv_slope5_norm",
    "vwap20_dist_atr", "bull_pin", "bear_pin", "bull_engulf",
    "bear_engulf", "inside_bar", "m15_ema20_50_atr",
    "m15_close_ema200_atr", "m15_trend",
]
N_FEATURES = len(FEATURE_ORDER)
FORWARD_BARS = 10          # 未来 10 根 M5，约 50 分钟。
BARRIER_ATR = 1.5          # 上下障碍均为信号时 ATR14 的 1.5 倍。
TRAIN_RATIO = 0.60         # 最早 60% 只用于拟合。
VALID_RATIO = 0.20         # 中间 20% 用于早停。
TEST_RATIO = 0.20          # 最近 20% 严格隔离。
ONNX_INPUT_NAME = "input"
ONNX_OUTPUT_NAME = "probabilities"
