# -*- coding: utf-8 -*-
"""
均线 + MACD 金叉死叉提醒(应用服务)。

口径(2026-12-16 用户确认的默认方案,参数可在「金叉死叉提醒」页改):
  - 品种默认 XAUUSD,周期默认 H1/H4(可勾选);
  - 均线:SMA 快慢线(默认 MA20/MA60)金叉/死叉;
  - MACD:标准参数 12/26/9,DIF 上穿/下穿 DEA 为金叉/死叉
    (计算复用 domain.indicators,与指标分析页同口径:
     MACD 信号线为 MT5 iMACD 的 SMA 口径);
  - 只用已收盘 K 线判定(网关 closed_bars),盘中未收盘信号不触发;
  - 同一信号(品种+周期+类型+方向+触发 K 线时间)只提醒一次,
    已触发集合存 sidecar,重启不重复推送;
  - 渠道:站内记录(提醒页可查)+ 微信(走现有 iLink 机器人通道)
    + 邮件(走站内现有邮件配置/SMTP,收件地址可单独配,留空用
    系统邮件配置的默认收件人);三个渠道可分别开关,发送回调
    由宿主注入。

配置/状态/记录全部存 sidecar local_settings(JSON),不改主库表结构。
保存配置后扫描线程下一轮即按新参数判定,无需重启。
宿主以守护线程周期调用 run_loop(同 price_alerts 模式)。
"""

from __future__ import annotations

import json
import threading
import time
from datetime import datetime

from ..domain import indicators as ind
from ..domain.patterns import (
    PATTERN_NAMES,
    SUPPORTED_PATTERNS,
    evaluate_patterns,
)
from ..infrastructure.persistence import sidecar

CONFIG_KEY = "cross_alert_config"
STATE_KEY = "cross_alert_state"
RECORDS_KEY = "cross_alert_records"
MAX_RECORDS = 100
MAX_FIRED_KEYS = 500
BARS_COUNT = 300          # 够 MA60 / MACD 播种与预热
SUPPORTED_TIMEFRAMES = ("M30", "H1", "H4", "D1")

DEFAULT_CONFIG = {
    "enabled": True,
    "symbol": "XAUUSD",
    "timeframes": ["H1", "H4"],
    "ma_fast": 20,
    "ma_slow": 60,
    "macd_fast": 12,
    "macd_slow": 26,
    "macd_signal": 9,
    "enable_pattern": True,
    "patterns": list(SUPPORTED_PATTERNS),
    "notify_site": True,
    "notify_weixin": True,
    "notify_email": True,
    "email_to": "",       # 留空 = 用系统邮件配置的默认收件人
}

_lock = threading.Lock()


# ---------------- 配置 ----------------

def _clamp_int(value, default: int, low: int = 2, high: int = 250) -> int:
    try:
        number = int(value)
    except (TypeError, ValueError):
        return default
    return max(low, min(high, number))


def normalize_config(raw) -> dict:
    """把外部传入/存量配置规整为合法配置(缺字段补默认,非法值纠正)。"""
    cfg = dict(DEFAULT_CONFIG)
    if isinstance(raw, dict):
        cfg.update({k: v for k, v in raw.items() if k in DEFAULT_CONFIG})
    cfg["enabled"] = bool(cfg["enabled"])
    cfg["enable_pattern"] = bool(cfg["enable_pattern"])
    if isinstance(raw, dict) and isinstance(raw.get("patterns"), (list, tuple)):
        patterns = []
        for pat in raw["patterns"]:
            name = str(pat).strip().lower()
            if name in SUPPORTED_PATTERNS and name not in patterns:
                patterns.append(name)
        cfg["patterns"] = patterns
    else:
        cfg["patterns"] = list(DEFAULT_CONFIG["patterns"])
    cfg["notify_site"] = bool(cfg["notify_site"])
    cfg["notify_weixin"] = bool(cfg["notify_weixin"])
    cfg["notify_email"] = bool(cfg["notify_email"])
    cfg["email_to"] = str(cfg["email_to"] or "").strip()[:254]
    symbol = str(cfg["symbol"] or "").strip().upper()
    cfg["symbol"] = symbol or DEFAULT_CONFIG["symbol"]
    timeframes = []
    if isinstance(cfg["timeframes"], (list, tuple)):
        for tf in cfg["timeframes"]:
            name = str(tf).strip().upper()
            if name in SUPPORTED_TIMEFRAMES and name not in timeframes:
                timeframes.append(name)
    cfg["timeframes"] = timeframes or list(DEFAULT_CONFIG["timeframes"])
    cfg["ma_fast"] = _clamp_int(cfg["ma_fast"], DEFAULT_CONFIG["ma_fast"])
    cfg["ma_slow"] = _clamp_int(cfg["ma_slow"], DEFAULT_CONFIG["ma_slow"])
    if cfg["ma_fast"] >= cfg["ma_slow"]:
        cfg["ma_fast"], cfg["ma_slow"] = (DEFAULT_CONFIG["ma_fast"],
                                          DEFAULT_CONFIG["ma_slow"])
    cfg["macd_fast"] = _clamp_int(cfg["macd_fast"],
                                  DEFAULT_CONFIG["macd_fast"])
    cfg["macd_slow"] = _clamp_int(cfg["macd_slow"],
                                  DEFAULT_CONFIG["macd_slow"])
    cfg["macd_signal"] = _clamp_int(cfg["macd_signal"],
                                    DEFAULT_CONFIG["macd_signal"])
    if cfg["macd_fast"] >= cfg["macd_slow"]:
        cfg["macd_fast"], cfg["macd_slow"] = (DEFAULT_CONFIG["macd_fast"],
                                              DEFAULT_CONFIG["macd_slow"])
    return cfg


def load_config() -> dict:
    raw = sidecar.get_setting(CONFIG_KEY, "")
    if not raw:
        return dict(DEFAULT_CONFIG)
    try:
        return normalize_config(json.loads(raw))
    except Exception:
        return dict(DEFAULT_CONFIG)


def save_config(raw) -> dict:
    cfg = normalize_config(raw)
    sidecar.set_setting(CONFIG_KEY, json.dumps(cfg, ensure_ascii=False))
    return cfg


# ---------------- 状态与记录(sidecar) ----------------

def _load_json(key: str, default):
    raw = sidecar.get_setting(key, "")
    if not raw:
        return default
    try:
        value = json.loads(raw)
    except Exception:
        return default
    return value if isinstance(value, type(default)) else default


def load_state() -> dict:
    state = _load_json(STATE_KEY, {})
    state.setdefault("fired", [])
    state.setdefault("last_scan_at", "")
    state.setdefault("last_error", "")
    return state


def _save_state(state: dict) -> None:
    state["fired"] = state.get("fired", [])[-MAX_FIRED_KEYS:]
    sidecar.set_setting(STATE_KEY, json.dumps(state, ensure_ascii=False))


def load_records() -> list[dict]:
    records = _load_json(RECORDS_KEY, [])
    return [r for r in records if isinstance(r, dict)]


def _append_record(record: dict) -> None:
    records = load_records()
    records.insert(0, record)
    sidecar.set_setting(
        RECORDS_KEY,
        json.dumps(records[:MAX_RECORDS], ensure_ascii=False))


# ---------------- 判定(纯函数,可单测) ----------------

def detect_cross(prev_fast, prev_slow, cur_fast, cur_slow):
    """金叉/死叉判定:上一根快线在慢线下(或相等)、本根上穿为金叉;
    上一根在上(或相等)、本根下穿为死叉;任一值缺失返回 None。
    恰好相等不算穿越(须严格穿过),避免贴线反复触发。"""
    if None in (prev_fast, prev_slow, cur_fast, cur_slow):
        return None
    if prev_fast <= prev_slow and cur_fast > cur_slow:
        return "golden"
    if prev_fast >= prev_slow and cur_fast < cur_slow:
        return "death"
    return None


def _bar_time_text(epoch) -> str:
    try:
        return datetime.fromtimestamp(int(epoch)).strftime(
            "%Y-%m-%d %H:%M:%S")
    except Exception:
        return str(epoch)


def evaluate_bars(bars: list[dict], config: dict) -> dict:
    """对已收盘 K 线(正序)判定最新一根是否刚发生金叉/死叉。

    返回 {"signals": [...], "snapshot": {...}|None}。数据不足
    (指标在最后两根任一根算不出来)时 signals 为空、snapshot
    给出能算的部分,绝不抛异常。
    """
    cfg = normalize_config(config)
    if not bars or len(bars) < 2:
        return {"signals": [], "snapshot": None}
    closes = [b["close"] for b in bars]
    ma_fast = ind.sma(closes, cfg["ma_fast"])
    ma_slow = ind.sma(closes, cfg["ma_slow"])
    dif_series, dea_series = ind.macd(
        closes, cfg["macd_fast"], cfg["macd_slow"], cfg["macd_signal"])

    last_bar = bars[-1]
    snapshot = {
        "bar_time": last_bar.get("time"),
        "bar_time_text": _bar_time_text(last_bar.get("time")),
        "close": last_bar["close"],
        "bars": len(bars),
        "ma_fast": ma_fast[-1],
        "ma_slow": ma_slow[-1],
        "dif": dif_series[-1],
        "dea": dea_series[-1],
    }

    signals = []
    ma_cross = detect_cross(ma_fast[-2], ma_slow[-2],
                            ma_fast[-1], ma_slow[-1])
    if ma_cross:
        signals.append({
            "kind": "ma",
            "cross": ma_cross,
            "bar_time": last_bar.get("time"),
            "bar_time_text": snapshot["bar_time_text"],
            "close": last_bar["close"],
            "fast_value": ma_fast[-1],
            "slow_value": ma_slow[-1],
            "prev_fast_value": ma_fast[-2],
            "prev_slow_value": ma_slow[-2],
        })
    macd_cross = detect_cross(dif_series[-2], dea_series[-2],
                              dif_series[-1], dea_series[-1])
    if macd_cross:
        signals.append({
            "kind": "macd",
            "cross": macd_cross,
            "bar_time": last_bar.get("time"),
            "bar_time_text": snapshot["bar_time_text"],
            "close": last_bar["close"],
            "fast_value": dif_series[-1],
            "slow_value": dea_series[-1],
            "prev_fast_value": dif_series[-2],
            "prev_slow_value": dea_series[-2],
        })

    pattern_hits = []
    if (cfg["enable_pattern"] and cfg["patterns"]
            and all(k in last_bar for k in ("open", "high", "low", "close"))):
        pattern_hits = evaluate_patterns(bars, cfg["patterns"])
        for hit in pattern_hits:
            direction = "bullish" if hit.direction > 0 else "bearish"
            signals.append({
                "kind": "pattern",
                "cross": "golden" if hit.direction > 0 else "death",
                "direction": direction,
                "pattern": hit.pattern,
                "pattern_label": hit.label,
                "reason": hit.reason,
                "bar_time": last_bar.get("time"),
                "bar_time_text": snapshot["bar_time_text"],
                "close": last_bar["close"],
                "pattern_high": hit.pattern_high,
                "pattern_low": hit.pattern_low,
            })
    snapshot["patterns"] = [h.label for h in pattern_hits]
    return {"signals": signals, "snapshot": snapshot}


def signal_label(config: dict, signal: dict) -> str:
    cfg = normalize_config(config)
    if signal["kind"] == "pattern":
        return (signal.get("pattern_label")
                or PATTERN_NAMES.get(signal.get("pattern", ""), "K线形态"))
    cross_text = "金叉" if signal["cross"] == "golden" else "死叉"
    if signal["kind"] == "ma":
        return f"MA{cfg['ma_fast']}/{cfg['ma_slow']} {cross_text}"
    return (f"MACD({cfg['macd_fast']}/{cfg['macd_slow']}/"
            f"{cfg['macd_signal']}) {cross_text}")


def format_message(symbol: str, timeframe: str, config: dict,
                   signal: dict) -> str:
    cfg = normalize_config(config)
    label = signal_label(cfg, signal)
    if signal["kind"] == "pattern":
        low = signal.get("pattern_low")
        high = signal.get("pattern_high")
        lines = [
            f"【形态提醒】{symbol} {timeframe} {label}",
            f"K线时间:{signal['bar_time_text']}(收盘确认)",
            f"收盘价:{signal['close']:.2f}",
        ]
        if low is not None and high is not None:
            lines.append(f"形态区间:{low:.2f} ~ {high:.2f}")
        if signal.get("reason"):
            lines.append(f"详情:{signal['reason']}")
        return "\n".join(lines)
    direction = "上穿" if signal["cross"] == "golden" else "下穿"
    if signal["kind"] == "ma":
        detail = (f"MA{cfg['ma_fast']} {signal['fast_value']:.2f} "
                  f"{direction} MA{cfg['ma_slow']} "
                  f"{signal['slow_value']:.2f}")
    else:
        detail = (f"DIF {signal['fast_value']:.3f} {direction} "
                  f"DEA {signal['slow_value']:.3f}")
    return (f"【金叉死叉提醒】{symbol} {timeframe} {label}\n"
            f"K线时间:{signal['bar_time_text']}(收盘确认)\n"
            f"收盘价:{signal['close']:.2f}\n"
            f"{detail}")


def format_subject(symbol: str, timeframe: str, config: dict,
                   signal: dict) -> str:
    prefix = "【形态提醒】" if signal["kind"] == "pattern" else "【金叉死叉提醒】"
    return f"{prefix}{symbol} {timeframe} {signal_label(config, signal)}"


# ---------------- 扫描 ----------------

def check_once(load_bars, notify_weixin, log, now_str,
               notify_email=None) -> list[dict]:
    """扫一轮:按当前配置逐周期取已收盘 K 线判定,新信号才提醒。

    load_bars(symbol, timeframe) -> 已收盘 K 线列表(正序),抛异常
    视为该周期取数失败(静默跳过、记 last_error,不刷日志)。
    notify_weixin(text) -> (成功, 说明),可为 None。
    notify_email(subject, text, to_addr) -> (成功, 说明),可为 None;
    to_addr 为空表示用系统邮件配置的默认收件人。
    返回本轮新触发的记录列表。
    """
    config = load_config()
    if not config["enabled"]:
        return []
    symbol = config["symbol"]
    fired_records: list[dict] = []
    last_error = ""
    for timeframe in config["timeframes"]:
        try:
            bars = load_bars(symbol, timeframe)
        except Exception as e:
            last_error = getattr(e, "detail", None) or str(e)
            continue
        result = evaluate_bars(bars or [], config)
        for signal in result["signals"]:
            if signal["kind"] == "pattern":
                key = "|".join([
                    symbol, timeframe, "pattern",
                    str(signal.get("pattern", "")),
                    str(signal.get("direction", signal["cross"])),
                    str(signal["bar_time"]),
                ])
            else:
                key = "|".join([
                    symbol, timeframe, signal["kind"], signal["cross"],
                    str(signal["bar_time"]),
                    f"{config['ma_fast']}/{config['ma_slow']}",
                    f"{config['macd_fast']}/{config['macd_slow']}/"
                    f"{config['macd_signal']}",
                ])
            with _lock:
                state = load_state()
                if key in state["fired"]:
                    continue
                state["fired"].append(key)
                _save_state(state)
            message = format_message(symbol, timeframe, config, signal)
            weixin_status = "未开启"
            if config["notify_weixin"] and notify_weixin is not None:
                try:
                    ok, note = notify_weixin(message)
                    weixin_status = "已发送" if ok else f"发送失败:{note}"
                except Exception as e:
                    weixin_status = f"发送失败:{e}"
            email_status = "未开启"
            if config["notify_email"] and notify_email is not None:
                try:
                    ok, note = notify_email(
                        format_subject(symbol, timeframe, config,
                                       signal),
                        message, config["email_to"])
                    email_status = "已发送" if ok else f"发送失败:{note}"
                except Exception as e:
                    email_status = f"发送失败:{e}"
            record = {
                "time": now_str(),
                "symbol": symbol,
                "timeframe": timeframe,
                "kind": signal["kind"],
                "cross": signal["cross"],
                "direction": signal.get("direction", ""),
                "pattern": signal.get("pattern", ""),
                "reason": signal.get("reason", ""),
                "label": signal_label(config, signal),
                "bar_time_text": signal["bar_time_text"],
                "close": round(signal["close"], 2),
                "message": message,
                "weixin_status": weixin_status,
                "email_status": email_status,
            }
            if config["notify_site"]:
                with _lock:
                    _append_record(record)
            log_prefix = "形态提醒" if signal["kind"] == "pattern" else "金叉死叉提醒"
            log(f"{log_prefix}:{symbol} {timeframe} {record['label']}"
                f" 收盘 {record['close']}"
                f"(K线 {signal['bar_time_text']},微信{weixin_status},"
                f"邮件{email_status})",
                "warn")
            fired_records.append(record)
    with _lock:
        state = load_state()
        state["last_scan_at"] = now_str()
        state["last_error"] = last_error
        _save_state(state)
    return fired_records


def run_loop(load_bars, notify_weixin, log, now_str,
             interval: float = 60.0, notify_email=None) -> None:
    while True:
        try:
            check_once(load_bars, notify_weixin, log, now_str,
                       notify_email=notify_email)
        except Exception:
            pass  # 单轮异常不退出循环(同 price_alerts 口径)
        time.sleep(interval)
