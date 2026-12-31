# -*- coding: utf-8 -*-
"""金叉死叉与 K 线形态提醒单元测试。"""

from __future__ import annotations

import os
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

APP_ROOT = Path(__file__).resolve().parents[1]
if str(APP_ROOT) not in sys.path:
    sys.path.insert(0, str(APP_ROOT))

from openorders.application import cross_alerts
from openorders.infrastructure.persistence import sidecar


def _make_flat_bars(count: int = 80, base: float = 3500.0, start_ts: int = 1798000000) -> list[dict]:
    return [
        {
            "time": start_ts + i * 3600,
            "open": base,
            "high": base + 1.0,
            "low": base - 1.0,
            "close": base,
        }
        for i in range(count)
    ]


class CrossAlertsPatternTests(unittest.TestCase):
    def setUp(self):
        self._tmpdir = tempfile.TemporaryDirectory()
        self._db_path = os.path.join(self._tmpdir.name, "test-sidecar.db")
        self._orig_env = os.environ.get("OPENORDERS_SIDECAR_DB")
        os.environ["OPENORDERS_SIDECAR_DB"] = self._db_path
        sidecar._ready_path = None

    def tearDown(self):
        sidecar._ready_path = None
        if self._orig_env is None:
            os.environ.pop("OPENORDERS_SIDECAR_DB", None)
        else:
            os.environ["OPENORDERS_SIDECAR_DB"] = self._orig_env
        self._tmpdir.cleanup()

    def test_normalize_config_defaults_and_backward_compat(self):
        legacy = {
            "enabled": True,
            "symbol": "XAUUSD",
            "timeframes": ["H1"],
            "ma_fast": 20,
            "ma_slow": 60,
        }
        cfg = cross_alerts.normalize_config(legacy)
        self.assertTrue(cfg["enable_pattern"])
        self.assertEqual(cfg["patterns"], ["pinbar", "inside_breakout", "engulfing"])

        custom = cross_alerts.normalize_config({
            "enable_pattern": True,
            "patterns": ["engulfing", "invalid_pat", "PINBAR", "engulfing"],
        })
        self.assertEqual(custom["patterns"], ["engulfing", "pinbar"])

        disabled = cross_alerts.normalize_config({
            "enable_pattern": False,
            "patterns": [],
        })
        self.assertFalse(disabled["enable_pattern"])
        self.assertEqual(disabled["patterns"], [])

    def test_evaluate_bars_detects_bullish_pinbar_and_respects_toggle(self):
        bars = _make_flat_bars(80, base=3500.0)
        bars.append({
            "time": bars[-1]["time"] + 3600,
            "open": 3499.5,
            "high": 3500.5,
            "low": 3488.0,
            "close": 3500.0,
        })

        res = cross_alerts.evaluate_bars(bars, cross_alerts.DEFAULT_CONFIG)
        pat_sigs = [s for s in res["signals"] if s["kind"] == "pattern"]
        self.assertEqual(len(pat_sigs), 1)
        sig = pat_sigs[0]
        self.assertEqual(sig["pattern"], "pinbar")
        self.assertEqual(sig["direction"], "bullish")
        self.assertEqual(sig["cross"], "golden")
        self.assertEqual(sig["pattern_label"], "看涨 Pinbar")
        self.assertIn("看涨 Pinbar", res["snapshot"]["patterns"])

        msg = cross_alerts.format_message("XAUUSD", "H1", cross_alerts.DEFAULT_CONFIG, sig)
        subj = cross_alerts.format_subject("XAUUSD", "H1", cross_alerts.DEFAULT_CONFIG, sig)
        self.assertIn("【形态提醒】XAUUSD H1 看涨 Pinbar", subj)
        self.assertIn("形态区间:3488.00 ~ 3500.50", msg)
        self.assertIn("详情:", msg)

        res_off = cross_alerts.evaluate_bars(
            bars, {**cross_alerts.DEFAULT_CONFIG, "enable_pattern": False}
        )
        self.assertEqual([s for s in res_off["signals"] if s["kind"] == "pattern"], [])

    def test_evaluate_bars_detects_bearish_engulfing_and_inside_breakout(self):
        bars = _make_flat_bars(70, base=3500.0)
        # 前阳后大阴 -> 看跌吞没
        bars.append({
            "time": bars[-1]["time"] + 3600,
            "open": 3500.0,
            "high": 3504.0,
            "low": 3499.0,
            "close": 3503.0,
        })
        bars.append({
            "time": bars[-1]["time"] + 3600,
            "open": 3504.0,
            "high": 3504.5,
            "low": 3496.0,
            "close": 3497.0,
        })
        res = cross_alerts.evaluate_bars(bars, {**cross_alerts.DEFAULT_CONFIG, "patterns": ["engulfing"]})
        pat_sigs = [s for s in res["signals"] if s["kind"] == "pattern"]
        self.assertEqual(len(pat_sigs), 1)
        self.assertEqual(pat_sigs[0]["pattern"], "engulfing")
        self.assertEqual(pat_sigs[0]["direction"], "bearish")
        self.assertEqual(pat_sigs[0]["cross"], "death")
        self.assertEqual(pat_sigs[0]["pattern_label"], "看跌吞没")

        # 母线 + 孕线 + 向上收盘突破 -> 看涨孕线突破
        bars2 = _make_flat_bars(70, base=3500.0)
        bars2.append({
            "time": bars2[-1]["time"] + 3600,
            "open": 3495.0,
            "high": 3510.0,
            "low": 3490.0,
            "close": 3505.0,
        })
        bars2.append({
            "time": bars2[-1]["time"] + 3600,
            "open": 3502.0,
            "high": 3507.0,
            "low": 3495.0,
            "close": 3500.0,
        })
        bars2.append({
            "time": bars2[-1]["time"] + 3600,
            "open": 3501.0,
            "high": 3515.0,
            "low": 3500.0,
            "close": 3513.0,
        })
        res2 = cross_alerts.evaluate_bars(bars2, {**cross_alerts.DEFAULT_CONFIG, "patterns": ["inside_breakout"]})
        pat_sigs2 = [s for s in res2["signals"] if s["kind"] == "pattern"]
        self.assertEqual(len(pat_sigs2), 1)
        self.assertEqual(pat_sigs2[0]["pattern"], "inside_breakout")
        self.assertEqual(pat_sigs2[0]["direction"], "bullish")
        self.assertEqual(pat_sigs2[0]["pattern_label"], "看涨孕线突破")

    def test_evaluate_bars_handles_close_only_bars_safely(self):
        bars = [{"time": 1798000000 + i * 3600, "close": 3500.0} for i in range(80)]
        res = cross_alerts.evaluate_bars(bars, cross_alerts.DEFAULT_CONFIG)
        self.assertEqual(res["signals"], [])
        self.assertEqual(res["snapshot"]["patterns"], [])

    def test_check_once_delivers_and_deduplicates_pattern_alert(self):
        cross_alerts.save_config({
            "enabled": True,
            "symbol": "XAUUSD",
            "timeframes": ["H1"],
            "enable_pattern": True,
            "patterns": ["pinbar"],
            "notify_site": True,
            "notify_weixin": True,
            "notify_email": True,
            "email_to": "test@example.com",
        })
        bars = _make_flat_bars(80, base=3500.0)
        bars.append({
            "time": bars[-1]["time"] + 3600,
            "open": 3499.5,
            "high": 3500.5,
            "low": 3488.0,
            "close": 3500.0,
        })

        wx_sent: list[str] = []
        mail_sent: list[tuple[str, str, str]] = []
        logs: list[str] = []

        def fake_wx(text: str):
            wx_sent.append(text)
            return True, "ok"

        def fake_mail(subject: str, text: str, to_addr: str):
            mail_sent.append((subject, text, to_addr))
            return True, "ok"

        first = cross_alerts.check_once(
            lambda sym, tf: bars,
            fake_wx,
            lambda msg, level="info": logs.append(msg),
            lambda: "2026-12-31 16:30:00",
            notify_email=fake_mail,
        )
        self.assertEqual(len(first), 1)
        self.assertEqual(first[0]["kind"], "pattern")
        self.assertEqual(first[0]["pattern"], "pinbar")
        self.assertEqual(first[0]["label"], "看涨 Pinbar")
        self.assertEqual(len(wx_sent), 1)
        self.assertEqual(len(mail_sent), 1)
        self.assertEqual(mail_sent[0][2], "test@example.com")
        self.assertIn("【形态提醒】", mail_sent[0][0])

        # 同一根 K 线重复扫描不再推送；即使修改 MA 参数也不应重推同一形态
        cross_alerts.save_config({
            "enabled": True,
            "symbol": "XAUUSD",
            "timeframes": ["H1"],
            "ma_fast": 10,
            "ma_slow": 30,
            "enable_pattern": True,
            "patterns": ["pinbar"],
        })
        second = cross_alerts.check_once(
            lambda sym, tf: bars,
            fake_wx,
            lambda msg, level="info": logs.append(msg),
            lambda: "2026-12-31 16:31:00",
            notify_email=fake_mail,
        )
        pat_second = [r for r in second if r["kind"] == "pattern"]
        self.assertEqual(pat_second, [])
        self.assertEqual(len(wx_sent), 1)
        self.assertEqual(len(cross_alerts.load_records()), 1)


if __name__ == "__main__":
    unittest.main()
