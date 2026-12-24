# -*- coding: utf-8 -*-
"""
条件触发推送与人工审批开仓（应用服务）：

  1. 规则配置（trade_approval_rules）：按品种、周期配置要监听的价格行为条件
     （Pinbar / 孕线突破 / 吞没），以及建议手数、止损止盈计算方式、有效期、
     推送通道（微信 / 邮件）。
  2. 后台扫描（scan_once / scan_rule）：拉取已收盘 K 线，调用领域层
     patterns.evaluate_patterns 检测触发；同一规则、同一根已收盘 K 线、
     同一形态方向通过唯一索引严格去重，不会重复推送。
  3. 推送通知：生成带可跳转审批链接（{public_base_url}/approvals?id=...&uid=...）
     的消息，经微信与邮件通道推给用户。
  4. 人工审批（approve / reject）：用户打开审批界面核对行情快照与参数（可微调手数/
     止损/止盈），点「通过并开仓」后经 EA 通道下单并留档 TradeOrderRecords；
     点「拒绝」则不开仓；超期自动标记 expired，防止过时信号误下单。
"""

from __future__ import annotations

import json
import os
import sqlite3
import threading
import uuid
from datetime import datetime, timedelta
from typing import Any

from ..domain.patterns import (
    PATTERN_NAMES,
    SUPPORTED_PATTERNS,
    PatternHit,
    evaluate_patterns,
    suggest_sl_tp,
)
from ..infrastructure.persistence import sidecar
from .errors import ServiceError

_TIME_FORMAT = "%Y-%m-%d %H:%M:%S"
_PUBLIC_URL_KEY = "approval_public_base_url"
_DEFAULT_NOTIFY_WX_KEY = "approval_default_notify_weixin"
_DEFAULT_NOTIFY_EMAIL_KEY = "approval_default_notify_email"
_DEFAULT_EXPIRE_MIN_KEY = "approval_default_expire_minutes"

_TF_CONST = {
    "M1": 1,
    "M5": 5,
    "M15": 15,
    "M30": 30,
    "H1": 16385,
    "H4": 16388,
    "D1": 16408,
    "W1": 32769,
}
_SL_MODES = ("pattern", "atr", "fixed")
_TP_MODES = ("rr", "fixed", "none")
_DIR_FILTERS = ("both", "buy", "sell")
_TREND_FILTERS = ("none", "ma200")


def _fmt_num(value: float) -> str:
    text = f"{float(value):.10f}".rstrip("0").rstrip(".")
    return text or "0"


def _fmt_bar_time(raw_time) -> str:
    if isinstance(raw_time, (int, float)):
        return datetime.fromtimestamp(int(raw_time)).strftime(_TIME_FORMAT)
    return str(raw_time or "")


def _parse_json(text: str | None, fallback: Any):
    if not text:
        return fallback
    try:
        return json.loads(text)
    except (ValueError, TypeError):
        return fallback


def _default_base_url() -> str:
    env_url = os.environ.get("OPENORDERS_PUBLIC_URL", "").strip()
    if env_url:
        return env_url.rstrip("/")
    host = os.environ.get("OPENORDERS_HOST", "127.0.0.1").strip() or "127.0.0.1"
    if host in ("0.0.0.0", "::"):
        host = "127.0.0.1"
    port = os.environ.get("OPENORDERS_PORT", "8899").strip() or "8899"
    return f"http://{host}:{port}"


def _rule_public(row) -> dict:
    patterns = _parse_json(row["patterns_json"], [])
    if not isinstance(patterns, list):
        patterns = []
    params = _parse_json(row["pattern_params_json"], {})
    if not isinstance(params, dict):
        params = {}
    return {
        "id": row["id"],
        "name": row["name"],
        "symbol": row["symbol"],
        "timeframe": row["timeframe"],
        "patterns": patterns,
        "pattern_params": params,
        "direction_filter": row["direction_filter"],
        "trend_filter": row["trend_filter"],
        "lot": float(row["lot"]),
        "sl_mode": row["sl_mode"],
        "sl_value": float(row["sl_value"]),
        "tp_mode": row["tp_mode"],
        "tp_value": float(row["tp_value"]),
        "expire_minutes": int(row["expire_minutes"]),
        "notify_weixin": bool(row["notify_weixin"]),
        "notify_email": bool(row["notify_email"]),
        "enabled": bool(row["enabled"]),
        "last_checked_at": row["last_checked_at"] or "",
        "last_bar_time": row["last_bar_time"] or "",
        "last_error": row["last_error"] or "",
        "created_at": row["created_at"] or "",
        "updated_at": row["updated_at"] or "",
    }


def _approval_public(row) -> dict:
    ctx = _parse_json(row["context_json"], {})
    if not isinstance(ctx, dict):
        ctx = {}
    return {
        "id": row["id"],
        "approval_uid": row["approval_uid"],
        "rule_id": row["rule_id"],
        "rule_name": row["rule_name"],
        "symbol": row["symbol"],
        "timeframe": row["timeframe"],
        "bar_time": row["bar_time"],
        "pattern": row["pattern"],
        "pattern_label": row["pattern_label"],
        "direction": row["direction"],
        "lot": float(row["lot"]),
        "suggested_entry": float(row["suggested_entry"]),
        "stop_loss": float(row["stop_loss"]),
        "take_profit": float(row["take_profit"]),
        "reason": row["reason"],
        "context": ctx,
        "status": row["status"],
        "created_at": row["created_at"],
        "expires_at": row["expires_at"],
        "decided_at": row["decided_at"] or "",
        "decided_by": row["decided_by"] or "",
        "decision_note": row["decision_note"] or "",
        "executed_lot": row["executed_lot"],
        "executed_sl": row["executed_sl"],
        "executed_tp": row["executed_tp"],
        "ea_request": row["ea_request"] or "",
        "ea_response": row["ea_response"] or "",
        "trade_order_record_id": row["trade_order_record_id"],
        "error": row["error"] or "",
        "notify_status": row["notify_status"] or "",
    }


class TradeApprovalService:
    def __init__(
        self,
        *,
        sidecar_connect=None,
        main_connect=None,
        gateway_factory=None,
        ea_send=None,
        record_writer=None,
        direction_validator=None,
        weixin_sender=None,
        email_sender=None,
        gate_checker=None,
        log=None,
        now_fn=None,
    ):
        self._sidecar_connect = sidecar_connect or sidecar.connect
        self._main_connect = main_connect
        self._gateway_factory = gateway_factory
        self._ea_send = ea_send
        self._record_writer = record_writer
        self._direction_validator = direction_validator
        self._weixin_sender = weixin_sender
        self._email_sender = email_sender
        # gate_checker():返回 MT5 账号对账闸门拦截原因或 None;
        # 审批通过下单前先查,被拦时审批单保持 pending 可稍后重试
        # (EA 通道内部还会再过一遍闸门,双保险)。
        self._gate_checker = gate_checker
        self._log = log or (lambda msg, level="info": None)
        self._now_fn = now_fn or datetime.now
        self._scan_lock = threading.Lock()

    def _now(self) -> datetime:
        return self._now_fn()

    def _now_str(self) -> str:
        return self._now().strftime(_TIME_FORMAT)

    # ---------------- 站点访问基地址配置 ----------------

    def _get_setting(self, conn, key: str, default: str = "") -> str:
        row = conn.execute(
            "SELECT value FROM local_settings WHERE key=?", (key,)
        ).fetchone()
        return row["value"] if row else default

    def _set_setting(self, conn, key: str, value: str) -> None:
        conn.execute(
            "INSERT INTO local_settings (key, value) VALUES (?, ?)"
            " ON CONFLICT(key) DO UPDATE SET value=excluded.value",
            (key, value),
        )
        conn.commit()

    def get_settings(self) -> dict:
        conn = self._sidecar_connect()
        try:
            configured = self._get_setting(conn, _PUBLIC_URL_KEY, "").strip()
            def_wx = self._get_setting(conn, _DEFAULT_NOTIFY_WX_KEY, "1") != "0"
            def_email = self._get_setting(conn, _DEFAULT_NOTIFY_EMAIL_KEY, "1") != "0"
            raw_exp = self._get_setting(conn, _DEFAULT_EXPIRE_MIN_KEY, "60")
        finally:
            conn.close()
        try:
            def_exp = max(1, min(1440, int(raw_exp or 60)))
        except ValueError:
            def_exp = 60
        return {
            "public_base_url": configured,
            "effective_base_url": configured or _default_base_url(),
            "default_notify_weixin": def_wx,
            "default_notify_email": def_email,
            "default_expire_minutes": def_exp,
        }

    def save_settings(
        self,
        public_base_url: str,
        *,
        default_notify_weixin: bool | None = None,
        default_notify_email: bool | None = None,
        default_expire_minutes: int | None = None,
    ) -> dict:
        url = (public_base_url or "").strip().rstrip("/")
        if url and not (url.startswith("http://") or url.startswith("https://")):
            raise ServiceError("站点访问地址须以 http:// 或 https:// 开头", 400)
        if default_expire_minutes is not None:
            try:
                exp_val = int(default_expire_minutes)
            except (TypeError, ValueError):
                raise ServiceError("默认有效期必须是整数分钟", 400)
            if exp_val < 1 or exp_val > 1440:
                raise ServiceError("默认有效期须在 1 到 1440 分钟之间", 400)
        conn = self._sidecar_connect()
        try:
            self._set_setting(conn, _PUBLIC_URL_KEY, url)
            if default_notify_weixin is not None:
                self._set_setting(
                    conn, _DEFAULT_NOTIFY_WX_KEY, "1" if default_notify_weixin else "0"
                )
            if default_notify_email is not None:
                self._set_setting(
                    conn, _DEFAULT_NOTIFY_EMAIL_KEY, "1" if default_notify_email else "0"
                )
            if default_expire_minutes is not None:
                self._set_setting(conn, _DEFAULT_EXPIRE_MIN_KEY, str(int(default_expire_minutes)))
        finally:
            conn.close()
        return self.get_settings()

    def build_approval_url(
        self, approval_id: int, approval_uid: str, fallback_base_url: str = ""
    ) -> str:
        settings = self.get_settings()
        base = (
            settings["public_base_url"]
            or (fallback_base_url or "").strip().rstrip("/")
            or _default_base_url()
        )
        return f"{base}/approvals?id={approval_id}&uid={approval_uid}"

    # ---------------- 规则管理 ----------------

    def _validate_rule(self, payload: dict, base: dict | None = None) -> dict:
        def pick(key: str, default: Any):
            if key in payload:
                return payload[key]
            return base[key] if base is not None else default

        name = str(pick("name", "")).strip()
        symbol = str(pick("symbol", "XAUUSD")).strip().upper()
        if not symbol:
            raise ServiceError("品种不能为空", 400)
        timeframe = str(pick("timeframe", "H1")).strip().upper()
        if timeframe not in _TF_CONST:
            raise ServiceError(
                f"不支持的周期 {timeframe}，可选：{', '.join(_TF_CONST)}", 400
            )
        raw_patterns = pick("patterns", list(SUPPORTED_PATTERNS))
        if not isinstance(raw_patterns, list):
            raise ServiceError("触发条件必须是列表", 400)
        patterns = [p for p in SUPPORTED_PATTERNS if p in raw_patterns]
        if not patterns:
            raise ServiceError("请至少选择一个触发条件（Pinbar / 孕线突破 / 吞没）", 400)

        raw_params = pick("pattern_params", {})
        if not isinstance(raw_params, dict):
            raw_params = {}

        direction_filter = str(pick("direction_filter", "both")).strip().lower()
        if direction_filter not in _DIR_FILTERS:
            raise ServiceError("方向过滤只能是 both / buy / sell", 400)

        trend_filter = str(pick("trend_filter", "none")).strip().lower()
        if trend_filter not in _TREND_FILTERS:
            raise ServiceError("趋势过滤只能是 none / ma200", 400)

        try:
            lot = float(pick("lot", 0.01))
        except (TypeError, ValueError):
            raise ServiceError("手数必须是数字", 400)
        if lot <= 0 or lot > 1000:
            raise ServiceError("手数须大于 0 且不超过 1000", 400)

        sl_mode = str(pick("sl_mode", "pattern")).strip().lower()
        if sl_mode not in _SL_MODES:
            raise ServiceError("止损模式只能是 pattern / atr / fixed", 400)
        try:
            sl_value = float(pick("sl_value", 0.0) or 0.0)
        except (TypeError, ValueError):
            raise ServiceError("止损参数必须是数字", 400)
        if sl_value < 0 or (sl_mode == "fixed" and sl_value <= 0):
            raise ServiceError("固定距离止损模式下，止损距离必须大于 0", 400)

        tp_mode = str(pick("tp_mode", "rr")).strip().lower()
        if tp_mode not in _TP_MODES:
            raise ServiceError("止盈模式只能是 rr / fixed / none", 400)
        try:
            tp_value = float(pick("tp_value", 2.0) or 0.0)
        except (TypeError, ValueError):
            raise ServiceError("止盈参数必须是数字", 400)
        if tp_value < 0 or (tp_mode in ("rr", "fixed") and tp_value <= 0):
            raise ServiceError("盈亏比或固定距离止盈参数必须大于 0", 400)

        try:
            expire_minutes = int(pick("expire_minutes", 60) or 60)
        except (TypeError, ValueError):
            raise ServiceError("审批有效期必须是整数分钟", 400)
        if expire_minutes < 1 or expire_minutes > 1440:
            raise ServiceError("审批有效期须在 1 到 1440 分钟之间", 400)

        if not name:
            pat_text = "、".join(PATTERN_NAMES[p] for p in patterns)
            name = f"{symbol} {timeframe} ({pat_text})"

        return {
            "name": name[:120],
            "symbol": symbol,
            "timeframe": timeframe,
            "patterns": patterns,
            "pattern_params": raw_params,
            "direction_filter": direction_filter,
            "trend_filter": trend_filter,
            "lot": lot,
            "sl_mode": sl_mode,
            "sl_value": sl_value,
            "tp_mode": tp_mode,
            "tp_value": tp_value,
            "expire_minutes": expire_minutes,
            "notify_weixin": 1 if pick("notify_weixin", True) else 0,
            "notify_email": 1 if pick("notify_email", True) else 0,
            "enabled": 1 if pick("enabled", True) else 0,
        }

    def list_rules(self) -> list[dict]:
        conn = self._sidecar_connect()
        try:
            rows = conn.execute(
                "SELECT * FROM trade_approval_rules ORDER BY id DESC"
            ).fetchall()
            return [_rule_public(r) for r in rows]
        finally:
            conn.close()

    def create_rule(self, payload: dict) -> dict:
        fields = self._validate_rule(payload)
        now = self._now_str()
        conn = self._sidecar_connect()
        try:
            cur = conn.execute(
                "INSERT INTO trade_approval_rules ("
                " name, symbol, timeframe, patterns_json, pattern_params_json,"
                " direction_filter, trend_filter, lot, sl_mode, sl_value,"
                " tp_mode, tp_value, expire_minutes, notify_weixin, notify_email,"
                " enabled, created_at, updated_at"
                ") VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)",
                (
                    fields["name"],
                    fields["symbol"],
                    fields["timeframe"],
                    json.dumps(fields["patterns"], ensure_ascii=False),
                    json.dumps(fields["pattern_params"], ensure_ascii=False),
                    fields["direction_filter"],
                    fields["trend_filter"],
                    fields["lot"],
                    fields["sl_mode"],
                    fields["sl_value"],
                    fields["tp_mode"],
                    fields["tp_value"],
                    fields["expire_minutes"],
                    fields["notify_weixin"],
                    fields["notify_email"],
                    fields["enabled"],
                    now,
                    now,
                ),
            )
            conn.commit()
            row = conn.execute(
                "SELECT * FROM trade_approval_rules WHERE id=?", (cur.lastrowid,)
            ).fetchone()
            return _rule_public(row)
        finally:
            conn.close()

    def update_rule(self, rule_id: int, payload: dict) -> dict:
        conn = self._sidecar_connect()
        try:
            existing = conn.execute(
                "SELECT * FROM trade_approval_rules WHERE id=?", (rule_id,)
            ).fetchone()
            if existing is None:
                raise ServiceError("触发规则不存在", 404)
            fields = self._validate_rule(payload, _rule_public(existing))
            now = self._now_str()
            conn.execute(
                "UPDATE trade_approval_rules SET"
                " name=?, symbol=?, timeframe=?, patterns_json=?, pattern_params_json=?,"
                " direction_filter=?, trend_filter=?, lot=?, sl_mode=?, sl_value=?,"
                " tp_mode=?, tp_value=?, expire_minutes=?, notify_weixin=?,"
                " notify_email=?, enabled=?, updated_at=? WHERE id=?",
                (
                    fields["name"],
                    fields["symbol"],
                    fields["timeframe"],
                    json.dumps(fields["patterns"], ensure_ascii=False),
                    json.dumps(fields["pattern_params"], ensure_ascii=False),
                    fields["direction_filter"],
                    fields["trend_filter"],
                    fields["lot"],
                    fields["sl_mode"],
                    fields["sl_value"],
                    fields["tp_mode"],
                    fields["tp_value"],
                    fields["expire_minutes"],
                    fields["notify_weixin"],
                    fields["notify_email"],
                    fields["enabled"],
                    now,
                    rule_id,
                ),
            )
            conn.commit()
            row = conn.execute(
                "SELECT * FROM trade_approval_rules WHERE id=?", (rule_id,)
            ).fetchone()
            return _rule_public(row)
        finally:
            conn.close()

    def delete_rule(self, rule_id: int) -> None:
        conn = self._sidecar_connect()
        try:
            cur = conn.execute(
                "DELETE FROM trade_approval_rules WHERE id=?", (rule_id,)
            )
            conn.commit()
            if cur.rowcount == 0:
                raise ServiceError("触发规则不存在", 404)
        finally:
            conn.close()

    # ---------------- 条件扫描与推送 ----------------

    def expire_stale(self) -> int:
        now = self._now_str()
        conn = self._sidecar_connect()
        try:
            cur = conn.execute(
                "UPDATE trade_approvals SET status='expired'"
                " WHERE status='pending' AND expires_at <> '' AND expires_at <= ?",
                (now,),
            )
            conn.commit()
            return int(cur.rowcount)
        finally:
            conn.close()

    def scan_once(self) -> dict:
        if not self._scan_lock.acquire(blocking=False):
            return {"checked": 0, "triggered": 0, "skipped": True}
        try:
            expired = self.expire_stale()
            conn = self._sidecar_connect()
            try:
                rows = conn.execute(
                    "SELECT id FROM trade_approval_rules WHERE enabled=1 ORDER BY id"
                ).fetchall()
                rule_ids = [r["id"] for r in rows]
            finally:
                conn.close()
            triggered = 0
            errors = 0
            for rid in rule_ids:
                try:
                    res = self.scan_rule(rid, manual=False)
                    triggered += len(res.get("created", []))
                except Exception as e:
                    errors += 1
                    self._log(f"开仓条件规则 #{rid} 扫描异常: {e}", "warn")
            return {
                "checked": len(rule_ids),
                "triggered": triggered,
                "expired": expired,
                "errors": errors,
            }
        finally:
            self._scan_lock.release()

    def scan_rule(
        self,
        rule_id: int,
        *,
        manual: bool = True,
        fallback_base_url: str = "",
    ) -> dict:
        conn = self._sidecar_connect()
        try:
            row = conn.execute(
                "SELECT * FROM trade_approval_rules WHERE id=?", (rule_id,)
            ).fetchone()
            if row is None:
                raise ServiceError("触发规则不存在", 404)
            rule = _rule_public(row)
        finally:
            conn.close()

        symbol = rule["symbol"]
        tf = rule["timeframe"]
        now_dt = self._now()
        now_text = now_dt.strftime(_TIME_FORMAT)

        try:
            if self._gateway_factory is None:
                raise ServiceError("未配置 MT5 网关", 503)
            gw = self._gateway_factory(symbol)
            bars = gw.closed_bars(_TF_CONST[tf], 240)
        except ServiceError as e:
            self._update_rule_check(rule_id, now_text, "", e.message)
            if manual:
                raise
            return {"rule_id": rule_id, "created": [], "error": e.message}
        except Exception as e:
            self._update_rule_check(rule_id, now_text, "", str(e))
            if manual:
                raise ServiceError(f"读取 {symbol} {tf} K 线失败: {e}", 503)
            return {"rule_id": rule_id, "created": [], "error": str(e)}

        if not bars:
            msg = f"未获取到 {symbol} {tf} 已收盘 K 线"
            self._update_rule_check(rule_id, now_text, "", msg)
            return {"rule_id": rule_id, "created": [], "note": msg}

        bar_time = _fmt_bar_time(bars[-1]["time"])
        if not manual and rule["last_bar_time"] == bar_time:
            self._update_rule_check(rule_id, now_text, bar_time, "")
            return {"rule_id": rule_id, "created": [], "note": "当前 K 线已扫描"}

        hits = evaluate_patterns(
            bars,
            rule["patterns"],
            direction_filter=rule["direction_filter"],
            trend_filter=rule["trend_filter"],
            params=rule["pattern_params"],
        )
        if not hits:
            self._update_rule_check(rule_id, now_text, bar_time, "")
            return {
                "rule_id": rule_id,
                "bar_time": bar_time,
                "created": [],
                "note": "未触发任何形态条件",
            }

        try:
            tick = gw.tick()
        except Exception:
            last_c = float(bars[-1]["close"])
            tick = {"bid": last_c, "ask": last_c}
        try:
            info = gw.symbol_info()
            digits = int(info.get("digits", 2) or 2)
            point = float(info.get("point", 0.01) or 0.01)
        except Exception:
            digits, point = 2, 0.01

        created: list[dict] = []
        for hit in hits:
            approval = self._create_from_hit(
                rule=rule,
                hit=hit,
                bars=bars,
                tick=tick,
                digits=digits,
                point=point,
                now_dt=now_dt,
                fallback_base_url=fallback_base_url,
            )
            if approval is not None:
                created.append(approval)

        self._update_rule_check(rule_id, now_text, bar_time, "")
        return {"rule_id": rule_id, "bar_time": bar_time, "created": created}

    def simulate_trigger(
        self,
        *,
        rule_id: int | None = None,
        symbol: str = "XAUUSD",
        timeframe: str = "H1",
        pattern: str = "pinbar",
        direction: str = "buy",
        lot: float = 0.01,
        expire_minutes: int = 60,
        notify_weixin: bool = True,
        notify_email: bool = True,
        fallback_base_url: str = "",
    ) -> dict:
        """创建一条模拟触发的待审批单并发送推送链接，便于验证推送与审批链路。"""
        rule = None
        if rule_id:
            conn = self._sidecar_connect()
            try:
                row = conn.execute(
                    "SELECT * FROM trade_approval_rules WHERE id=?", (rule_id,)
                ).fetchone()
                if row is not None:
                    rule = _rule_public(row)
            finally:
                conn.close()

        if rule is not None:
            symbol = rule["symbol"]
            timeframe = rule["timeframe"]
            lot = rule["lot"]
            expire_minutes = rule["expire_minutes"]
            notify_weixin = rule["notify_weixin"]
            notify_email = rule["notify_email"]
            if not pattern and rule["patterns"]:
                pattern = rule["patterns"][0]

        symbol = symbol.strip().upper() or "XAUUSD"
        timeframe = timeframe.strip().upper() or "H1"
        if pattern not in SUPPORTED_PATTERNS:
            pattern = "pinbar"
        is_buy = str(direction).lower() != "sell"
        dir_int = 1 if is_buy else -1

        bars: list[dict] = []
        tick: dict = {}
        digits, point = 2, 0.01
        if self._gateway_factory is not None:
            try:
                gw = self._gateway_factory(symbol)
                bars = gw.closed_bars(_TF_CONST.get(timeframe, 16385), 60)
                tick = gw.tick()
                info = gw.symbol_info()
                digits = int(info.get("digits", 2) or 2)
                point = float(info.get("point", 0.01) or 0.01)
            except Exception:
                pass

        if not bars:
            base = 2650.0
            now_ts = int(self._now().timestamp())
            step_sec = 3600
            bars = []
            for idx in range(10):
                t = now_ts - (10 - idx) * step_sec
                o = base + (idx - 5) * 1.2
                c = o + (1.5 if is_buy else -1.5)
                h = max(o, c) + (1.0 if is_buy else 7.5)
                l = min(o, c) - (7.5 if is_buy else 1.0)
                bars.append(
                    {
                        "time": t,
                        "open": round(o, 2),
                        "high": round(h, 2),
                        "low": round(l, 2),
                        "close": round(c, 2),
                    }
                )
        if not tick:
            last_c = float(bars[-1]["close"])
            tick = {"bid": last_c, "ask": round(last_c + point * 20, digits)}

        last_bar = bars[-1]
        pat_name = PATTERN_NAMES.get(pattern, pattern)
        hit = PatternHit(
            pattern=pattern,
            direction=dir_int,
            label=f"{'看涨' if is_buy else '看跌'} {pat_name}（模拟测试）",
            reason=f"手动模拟触发 {symbol} {timeframe} {pat_name} 测试审批链路",
            bar_time="",
            pattern_high=float(last_bar["high"]),
            pattern_low=float(last_bar["low"]),
            metrics={"simulated": True},
        )
        fake_rule = rule or {
            "id": 0,
            "name": "模拟测试触发",
            "symbol": symbol,
            "timeframe": timeframe,
            "lot": lot,
            "sl_mode": "pattern",
            "sl_value": 0.0,
            "tp_mode": "rr",
            "tp_value": 2.0,
            "expire_minutes": expire_minutes,
            "notify_weixin": notify_weixin,
            "notify_email": notify_email,
        }
        approval = self._create_from_hit(
            rule={**fake_rule, "id": 0},  # rule_id=0 不参与 K 线唯一去重
            hit=hit,
            bars=bars,
            tick=tick,
            digits=digits,
            point=point,
            now_dt=self._now(),
            fallback_base_url=fallback_base_url,
            dedup_bar_time="",
        )
        if approval is None:
            raise ServiceError("模拟审批单创建失败", 500)
        return approval

    def _update_rule_check(
        self, rule_id: int, checked_at: str, bar_time: str, error: str
    ) -> None:
        conn = self._sidecar_connect()
        try:
            if bar_time:
                conn.execute(
                    "UPDATE trade_approval_rules"
                    " SET last_checked_at=?, last_bar_time=?, last_error=?"
                    " WHERE id=?",
                    (checked_at, bar_time, error[:500], rule_id),
                )
            else:
                conn.execute(
                    "UPDATE trade_approval_rules"
                    " SET last_checked_at=?, last_error=? WHERE id=?",
                    (checked_at, error[:500], rule_id),
                )
            conn.commit()
        finally:
            conn.close()

    def _create_from_hit(
        self,
        *,
        rule: dict,
        hit: PatternHit,
        bars: list[dict],
        tick: dict,
        digits: int,
        point: float,
        now_dt: datetime,
        fallback_base_url: str = "",
        dedup_bar_time: str | None = None,
    ) -> dict | None:
        is_buy = hit.direction > 0
        direction_str = "buy" if is_buy else "sell"
        entry = float(tick["ask"] if is_buy else tick["bid"])
        sl, tp = suggest_sl_tp(
            hit,
            entry,
            bars,
            sl_mode=rule["sl_mode"],
            sl_value=rule["sl_value"],
            tp_mode=rule["tp_mode"],
            tp_value=rule["tp_value"],
            digits=digits,
            point=point,
        )
        bar_time_text = (
            _fmt_bar_time(hit.bar_time)
            if dedup_bar_time is None
            else dedup_bar_time
        )
        created_at = now_dt.strftime(_TIME_FORMAT)
        expires_at = (
            now_dt + timedelta(minutes=int(rule["expire_minutes"]))
        ).strftime(_TIME_FORMAT)
        uid = uuid.uuid4().hex[:16]

        recent_bars = [
            {
                "time": _fmt_bar_time(b["time"]),
                "open": float(b["open"]),
                "high": float(b["high"]),
                "low": float(b["low"]),
                "close": float(b["close"]),
            }
            for b in bars[-12:]
        ]
        context = {
            "tick": {"bid": float(tick["bid"]), "ask": float(tick["ask"])},
            "pattern_high": hit.pattern_high,
            "pattern_low": hit.pattern_low,
            "metrics": hit.metrics,
            "recent_bars": recent_bars,
            "digits": digits,
        }

        conn = self._sidecar_connect()
        try:
            try:
                cur = conn.execute(
                    "INSERT INTO trade_approvals ("
                    " approval_uid, rule_id, rule_name, symbol, timeframe,"
                    " bar_time, pattern, pattern_label, direction, lot,"
                    " suggested_entry, stop_loss, take_profit, reason,"
                    " context_json, status, created_at, expires_at"
                    ") VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)",
                    (
                        uid,
                        int(rule["id"]),
                        rule["name"],
                        rule["symbol"],
                        rule["timeframe"],
                        bar_time_text,
                        hit.pattern,
                        hit.label,
                        direction_str,
                        float(rule["lot"]),
                        round(entry, digits),
                        sl,
                        tp,
                        hit.reason,
                        json.dumps(context, ensure_ascii=False),
                        "pending",
                        created_at,
                        expires_at,
                    ),
                )
                conn.commit()
                approval_id = int(cur.lastrowid)
            except sqlite3.IntegrityError:
                # 同一规则在同一根已收盘 K 线上同形态同方向已触发过，直接跳过
                return None
        finally:
            conn.close()

        jump_url = self.build_approval_url(approval_id, uid, fallback_base_url)
        notify_status = self._dispatch_notification(
            rule=rule,
            approval_id=approval_id,
            hit=hit,
            direction_str=direction_str,
            entry=round(entry, digits),
            sl=sl,
            tp=tp,
            expires_at=expires_at,
            jump_url=jump_url,
        )

        conn = self._sidecar_connect()
        try:
            conn.execute(
                "UPDATE trade_approvals SET notify_status=? WHERE id=?",
                (notify_status[:500], approval_id),
            )
            conn.commit()
            row = conn.execute(
                "SELECT * FROM trade_approvals WHERE id=?", (approval_id,)
            ).fetchone()
            item = _approval_public(row)
            item["approval_url"] = jump_url
            return item
        finally:
            conn.close()

    def _dispatch_notification(
        self,
        *,
        rule: dict,
        approval_id: int,
        hit: PatternHit,
        direction_str: str,
        entry: float,
        sl: float,
        tp: float,
        expires_at: str,
        jump_url: str,
    ) -> str:
        dir_cn = "买入（Buy）" if direction_str == "buy" else "卖出（Sell）"
        tp_text = _fmt_num(tp) if tp > 0 else "不设"
        text = (
            "【开仓审批通知】\n"
            f"品种：{rule['symbol']}（{rule['timeframe']}）\n"
            f"触发条件：{hit.label}\n"
            f"规则：{rule['name']}\n"
            f"建议方向：{dir_cn}\n"
            f"参考现价：{_fmt_num(entry)}\n"
            f"建议手数：{_fmt_num(rule['lot'])} 手\n"
            f"建议止损：{_fmt_num(sl)}\n"
            f"建议止盈：{tp_text}\n"
            f"触发说明：{hit.reason}\n"
            f"有效期至：{expires_at}\n\n"
            f"请点击以下链接打开审批界面（通过后才开仓）：\n{jump_url}"
        )
        results: list[str] = []
        if rule.get("notify_weixin") and self._weixin_sender is not None:
            try:
                ok, note = self._weixin_sender(text)
                results.append("微信:已发送" if ok else f"微信:失败({note})")
            except Exception as e:
                results.append(f"微信:异常({e})")
        if rule.get("notify_email") and self._email_sender is not None:
            subject = (
                f"OpenOrders 开仓审批: {rule['symbol']} "
                f"{'买入' if direction_str == 'buy' else '卖出'} ({hit.label})"
            )
            try:
                ok, note = self._email_sender(subject, text)
                results.append("邮件:已发送" if ok else f"邮件:失败({note})")
            except Exception as e:
                results.append(f"邮件:异常({e})")
        status_text = "；".join(results) if results else "未启用外部推送（仅站点待审批）"
        self._log(
            f"开仓审批 #{approval_id} {rule['symbol']} {rule['timeframe']} "
            f"{hit.label} -> {status_text} | {jump_url}"
        )
        return status_text

    # ---------------- 大模型自动交易发审批 ----------------

    def create_from_autotrade(
        self,
        *,
        config_id: int,
        config_name: str,
        symbol: str,
        timeframe: str,
        direction: str,
        lot: float,
        entry: float,
        stop_loss: float,
        take_profit: float,
        sl_distance: float,
        tp_distance: float,
        confidence: float,
        reason: str,
        expire_minutes: int = 30,
        digits: int = 2,
        tick: dict | None = None,
    ) -> dict | None:
        """自动交易决策达标后生成待审批单(不下单),复用同一张
        trade_approvals 表与审批界面/通知通道。同一配置已有
        pending 审批单时返回 None(不重复生成,等人工裁决或过期)。
        止损/止盈距离存 context,审批通过时按当时市价重算。"""
        self.expire_stale()
        conn = self._sidecar_connect()
        try:
            rows = conn.execute(
                "SELECT context_json FROM trade_approvals"
                " WHERE status='pending' AND pattern='autotrade'"
            ).fetchall()
            for r in rows:
                ctx = _parse_json(r["context_json"], {})
                if isinstance(ctx, dict) and \
                        ctx.get("autotrade_config_id") == int(config_id):
                    return None
        finally:
            conn.close()

        now_dt = self._now()
        created_at = now_dt.strftime(_TIME_FORMAT)
        expires_at = (
            now_dt + timedelta(minutes=max(1, int(expire_minutes)))
        ).strftime(_TIME_FORMAT)
        uid = uuid.uuid4().hex[:16]
        context = {
            "source": "autotrade",
            "autotrade_config_id": int(config_id),
            "autotrade_config_name": config_name,
            "confidence": float(confidence),
            "sl_distance": float(sl_distance),
            "tp_distance": float(tp_distance),
            "digits": int(digits),
            "tick": {
                "bid": float((tick or {}).get("bid") or 0),
                "ask": float((tick or {}).get("ask") or 0),
            },
        }
        conn = self._sidecar_connect()
        try:
            cur = conn.execute(
                "INSERT INTO trade_approvals ("
                " approval_uid, rule_id, rule_name, symbol, timeframe,"
                " bar_time, pattern, pattern_label, direction, lot,"
                " suggested_entry, stop_loss, take_profit, reason,"
                " context_json, status, created_at, expires_at"
                ") VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)",
                (
                    uid, 0, f"自动交易「{config_name}」", symbol,
                    timeframe, "", "autotrade", "大模型自动交易",
                    direction, float(lot), round(float(entry), digits),
                    round(float(stop_loss), digits),
                    round(float(take_profit), digits) if take_profit else 0,
                    str(reason or "")[:500],
                    json.dumps(context, ensure_ascii=False),
                    "pending", created_at, expires_at,
                ),
            )
            conn.commit()
            approval_id = int(cur.lastrowid)
        finally:
            conn.close()

        jump_url = self.build_approval_url(approval_id, uid)
        notify_status = self._dispatch_autotrade_notification(
            config_name=config_name, symbol=symbol,
            timeframe=timeframe, direction=direction, lot=float(lot),
            entry=round(float(entry), digits),
            sl=round(float(stop_loss), digits),
            tp=round(float(take_profit), digits) if take_profit else 0,
            confidence=float(confidence), reason=str(reason or ""),
            expires_at=expires_at, jump_url=jump_url,
            approval_id=approval_id)
        conn = self._sidecar_connect()
        try:
            conn.execute(
                "UPDATE trade_approvals SET notify_status=? WHERE id=?",
                (notify_status[:500], approval_id),
            )
            conn.commit()
            row = conn.execute(
                "SELECT * FROM trade_approvals WHERE id=?", (approval_id,)
            ).fetchone()
            item = _approval_public(row)
            item["approval_url"] = jump_url
            return item
        finally:
            conn.close()

    def _dispatch_autotrade_notification(
        self, *, config_name, symbol, timeframe, direction, lot,
        entry, sl, tp, confidence, reason, expires_at, jump_url,
        approval_id,
    ) -> str:
        settings = self.get_settings()
        dir_cn = "买入（Buy）" if direction == "buy" else "卖出（Sell）"
        tp_text = _fmt_num(tp) if tp > 0 else "不设"
        text = (
            "【自动交易审批通知】\n"
            f"配置：{config_name}\n"
            f"品种：{symbol}（{timeframe}）\n"
            f"建议方向：{dir_cn}\n"
            f"参考现价：{_fmt_num(entry)}\n"
            f"建议手数：{_fmt_num(lot)} 手\n"
            f"建议止损：{_fmt_num(sl)}\n"
            f"建议止盈：{tp_text}\n"
            f"置信度：{confidence:.2f}\n"
            f"决策理由：{reason[:300]}\n"
            f"有效期至：{expires_at}\n\n"
            "审批通过后按当时市价下单（止损止盈按配置距离重算），"
            f"拒绝或过期不下单。请打开审批界面裁决：\n{jump_url}"
        )
        results: list[str] = []
        if settings["default_notify_weixin"] \
                and self._weixin_sender is not None:
            try:
                ok, note = self._weixin_sender(text)
                results.append("微信:已发送" if ok else f"微信:失败({note})")
            except Exception as e:
                results.append(f"微信:异常({e})")
        if settings["default_notify_email"] \
                and self._email_sender is not None:
            subject = (
                f"OpenOrders 自动交易审批: {symbol} "
                f"{'买入' if direction == 'buy' else '卖出'}"
                f"（{config_name}）"
            )
            try:
                ok, note = self._email_sender(subject, text)
                results.append("邮件:已发送" if ok else f"邮件:失败({note})")
            except Exception as e:
                results.append(f"邮件:异常({e})")
        status_text = "；".join(results) if results else "未启用外部推送（仅站点待审批）"
        self._log(
            f"自动交易审批 #{approval_id} {config_name} {symbol} "
            f"{direction} -> {status_text} | {jump_url}"
        )
        return status_text

    # ---------------- 审批列表与裁决 ----------------

    def list_approvals(self, status: str = "", limit: int = 100) -> list[dict]:
        self.expire_stale()
        limit = max(1, min(300, int(limit or 100)))
        conn = self._sidecar_connect()
        try:
            if status:
                rows = conn.execute(
                    "SELECT * FROM trade_approvals WHERE status=?"
                    " ORDER BY id DESC LIMIT ?",
                    (status, limit),
                ).fetchall()
            else:
                rows = conn.execute(
                    "SELECT * FROM trade_approvals ORDER BY id DESC LIMIT ?",
                    (limit,),
                ).fetchall()
            return [_approval_public(r) for r in rows]
        finally:
            conn.close()

    def get_approval(self, approval_id: int, uid: str = "") -> dict:
        self.expire_stale()
        conn = self._sidecar_connect()
        try:
            row = conn.execute(
                "SELECT * FROM trade_approvals WHERE id=?", (approval_id,)
            ).fetchone()
            if row is None:
                raise ServiceError("审批单不存在", 404)
            if uid and row["approval_uid"] != uid:
                raise ServiceError("审批单校验码不匹配", 404)
            return _approval_public(row)
        finally:
            conn.close()

    def approve(
        self,
        approval_id: int,
        operator: str,
        payload: dict | None = None,
    ) -> dict:
        payload = payload or {}
        self.expire_stale()
        conn = self._sidecar_connect()
        try:
            row = conn.execute(
                "SELECT * FROM trade_approvals WHERE id=?", (approval_id,)
            ).fetchone()
            if row is None:
                raise ServiceError("审批单不存在", 404)
            item = _approval_public(row)
        finally:
            conn.close()

        if item["status"] == "expired":
            raise ServiceError("该审批单已超过有效期，不可开仓", 400)
        if item["status"] != "pending":
            raise ServiceError(
                f"该审批单当前状态为「{item['status']}」，不可重复审批", 409
            )

        try:
            lot = float(
                payload["lot"] if payload.get("lot") is not None else item["lot"]
            )
            sl = float(
                payload["stop_loss"]
                if payload.get("stop_loss") is not None
                else item["stop_loss"]
            )
            tp = float(
                payload["take_profit"]
                if payload.get("take_profit") is not None
                else item["take_profit"]
            )
        except (TypeError, ValueError):
            raise ServiceError("手数、止损、止盈必须为有效数字", 400)

        note = str(payload.get("note") or "").strip()[:300]
        if lot <= 0:
            raise ServiceError("手数必须大于 0", 400)
        if sl <= 0:
            raise ServiceError("请填写大于 0 的止损价格", 400)
        if tp < 0:
            raise ServiceError("止盈价格不能为负数", 400)

        symbol = item["symbol"]
        is_buy = item["direction"] == "buy"

        # MT5 账号对账闸门:被拦时不下单且审批单保持 pending,
        # 账号切对后可重新审批(EA 通道内部还会再过一遍闸门)。
        if self._gate_checker is not None:
            gate_reason = self._gate_checker()
            if gate_reason:
                raise ServiceError(
                    f"MT5 账号对账闸门拦截，未下单：{gate_reason}", 409)

        # 自动交易审批单:审批人未手动改止损/止盈时,按审批通过
        # 时市价 + 配置距离重算(价格以通过时为准,不用过期建议价)。
        ea_symbol = symbol
        gw = None
        if self._gateway_factory is not None:
            try:
                gw = self._gateway_factory(symbol)
                resolved = (getattr(gw, "symbol", "") or "").strip()
                if resolved:
                    ea_symbol = resolved
            except Exception as e:
                self._log(f"审批 #{approval_id} 获取 MT5 网关失败({symbol}): {e}", "warn")

        ctx = item.get("context") or {}
        if ctx.get("source") == "autotrade" \
                and payload.get("stop_loss") is None \
                and payload.get("take_profit") is None \
                and gw is not None:
            try:
                tick = gw.tick()
                resolved = (getattr(gw, "symbol", "") or "").strip()
                if resolved:
                    ea_symbol = resolved
                entry_now = float(tick["ask"] if is_buy else tick["bid"])
                digits = int(ctx.get("digits") or 2)
                sl_dist = float(ctx.get("sl_distance") or 0)
                tp_dist = float(ctx.get("tp_distance") or 0)
                if entry_now > 0 and sl_dist > 0:
                    sl = round(entry_now - sl_dist if is_buy
                               else entry_now + sl_dist, digits)
                    tp = round(entry_now + tp_dist if is_buy
                               else entry_now - tp_dist, digits) \
                        if tp_dist > 0 else 0.0
            except Exception as e:
                self._log(
                    f"审批 #{approval_id} 按市价重算止损止盈失败,"
                    f"沿用建议价: {e}", "warn")

        # 下单前用实时报价校验止盈止损方向（若取不到报价则不强拦，同全站下单口径）
        if gw is not None and self._direction_validator is not None:
            try:
                tick = gw.tick()
                resolved = (getattr(gw, "symbol", "") or "").strip()
                if resolved:
                    ea_symbol = resolved
                err = self._direction_validator(
                    is_buy, ea_symbol, sl, tp, tick["bid"], tick["ask"]
                )
                if err:
                    raise ServiceError(err, 400)
            except ServiceError:
                raise
            except Exception as e:
                self._log(f"审批下单前报价校验跳过({symbol}): {e}", "warn")

        # 原子抢占 pending -> executing，防止双击或并发重复下单
        conn = self._sidecar_connect()
        try:
            cur = conn.execute(
                "UPDATE trade_approvals SET status='executing'"
                " WHERE id=? AND status='pending'",
                (approval_id,),
            )
            conn.commit()
            if cur.rowcount == 0:
                raise ServiceError("该审批单已被处理或正在执行中", 409)
        finally:
            conn.close()

        operation = "Buy" if is_buy else "Sell"
        path = "/api/Buy" if is_buy else "/api/Sell"
        ea_request = (
            f"{path}?Symbol={ea_symbol}&Lot={_fmt_num(lot)}&Sl={_fmt_num(sl)}"
        )
        if tp > 0:
            ea_request += f"&Tp={_fmt_num(tp)}"
        ea_request += f"&Comment=OOAPR-{approval_id}"

        ea_response = ""
        error_msg = ""
        succeeded = False
        try:
            if self._ea_send is None:
                raise ServiceError("未配置 EA 下单通道", 503)
            ea_response = self._ea_send(ea_request)
            succeeded = "成功" in ea_response and "失败" not in ea_response
            if not succeeded:
                error_msg = f"EA 返回未成功: {ea_response.strip()[:300]}"
        except ServiceError as e:
            error_msg = e.message
            ea_response = f"EA request failed: {e.message}"
        except Exception as e:
            error_msg = str(e)
            ea_response = f"EA request failed: {e}"

        record_id = None
        if self._main_connect is not None and self._record_writer is not None:
            try:
                mconn = self._main_connect()
                try:
                    full_reason = (
                        f"人工审批开仓 #{approval_id}（{item['pattern_label']}）："
                        f"{item['reason']}"
                        + (f" | 审批备注：{note}" if note else "")
                    )[:500]
                    record_id = self._record_writer(
                        mconn,
                        operation=operation,
                        symbol=ea_symbol,
                        lot=lot,
                        sl=sl,
                        tp=tp,
                        reason=full_reason,
                        ea_request=ea_request,
                        ea_response=ea_response,
                    )
                    mconn.commit()
                finally:
                    mconn.close()
            except Exception as e:
                self._log(
                    f"审批 #{approval_id} 留档 TradeOrderRecords 失败: {e}",
                    "error",
                )

        final_status = "approved" if succeeded else "failed"
        decided_at = self._now_str()
        conn = self._sidecar_connect()
        try:
            conn.execute(
                "UPDATE trade_approvals SET"
                " status=?, decided_at=?, decided_by=?, decision_note=?,"
                " executed_lot=?, executed_sl=?, executed_tp=?,"
                " ea_request=?, ea_response=?, trade_order_record_id=?, error=?"
                " WHERE id=?",
                (
                    final_status,
                    decided_at,
                    operator or "",
                    note,
                    lot,
                    sl,
                    tp,
                    ea_request,
                    ea_response[:16000],
                    record_id,
                    error_msg[:500],
                    approval_id,
                ),
            )
            conn.commit()
            row = conn.execute(
                "SELECT * FROM trade_approvals WHERE id=?", (approval_id,)
            ).fetchone()
            result = _approval_public(row)
        finally:
            conn.close()

        self._log(
            f"审批开仓 #{approval_id} {symbol} {operation} {lot:g}手 "
            f"结果={final_status} 操作人={operator or '-'}"
            + (f" 错误={error_msg}" if error_msg else ""),
            "info" if succeeded else "warn",
        )
        return result

    def reject(
        self, approval_id: int, operator: str, note: str = ""
    ) -> dict:
        self.expire_stale()
        decided_at = self._now_str()
        clean_note = (note or "").strip()[:300]
        conn = self._sidecar_connect()
        try:
            row = conn.execute(
                "SELECT status FROM trade_approvals WHERE id=?", (approval_id,)
            ).fetchone()
            if row is None:
                raise ServiceError("审批单不存在", 404)
            if row["status"] == "expired":
                raise ServiceError("该审批单已超过有效期", 400)
            if row["status"] != "pending":
                raise ServiceError(
                    f"该审批单当前状态为「{row['status']}」，不可再拒绝", 409
                )
            cur = conn.execute(
                "UPDATE trade_approvals SET status='rejected', decided_at=?,"
                " decided_by=?, decision_note=? WHERE id=? AND status='pending'",
                (decided_at, operator or "", clean_note, approval_id),
            )
            conn.commit()
            if cur.rowcount == 0:
                raise ServiceError("该审批单已被处理", 409)
            updated = conn.execute(
                "SELECT * FROM trade_approvals WHERE id=?", (approval_id,)
            ).fetchone()
            self._log(
                f"审批拒绝 #{approval_id} 操作人={operator or '-'}"
                + (f" 备注={clean_note}" if clean_note else "")
            )
            return _approval_public(updated)
        finally:
            conn.close()
