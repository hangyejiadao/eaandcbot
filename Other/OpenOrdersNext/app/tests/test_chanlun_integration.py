# -*- coding: utf-8 -*-
"""Chanlun-Engine 内嵌集成测试：覆盖核心校验、原生执行协议、MT5 桥接与鉴权静态托管。"""

from __future__ import annotations

import json
import math
import sys
import unittest
from pathlib import Path
from unittest import mock

APP_ROOT = Path(__file__).resolve().parents[1]
if str(APP_ROOT) not in sys.path:
    sys.path.insert(0, str(APP_ROOT))

from fastapi.testclient import TestClient

from openorders.infrastructure.chanlun_engine import (
    CHANLUN_TF_SPECS,
    EmbeddedChanlun,
    build_mt5_dataset,
    convert_mt5_bars_to_chanlun,
    normalize_chanlun_timeframe,
)
from openorders.web import app as web_app


def _make_wave_mt5_bars(
    count: int = 180,
    step_sec: int = 3600,
    start_ts: int = 1735689600,  # 2025-01-01T00:00:00Z
) -> list[dict]:
    """生成具有清晰多段波峰波谷的合成 MT5 已收盘 K 线（用于稳定产生分型、笔与中枢）。"""
    bars: list[dict] = []
    price = 2600.0
    for i in range(count):
        # 叠加两个周期波动 + 微幅上升趋势
        wave = 28.0 * math.sin(i / 6.5) + 12.0 * math.cos(i / 17.0) + 0.12 * i
        target = 2600.0 + wave
        o = price
        c = round(target, 2)
        h = round(max(o, c) + 4.5 + (i % 3) * 0.8, 2)
        l = round(min(o, c) - 4.5 - ((i + 1) % 3) * 0.8, 2)
        bars.append(
            {
                "time": start_ts + i * step_sec,
                "open": round(o, 2),
                "high": h,
                "low": l,
                "close": c,
                "tick_volume": 800 + (i % 25) * 35,
            }
        )
        price = c
    return bars


class _FakeMt5Gateway:
    def __init__(self, symbol: str = "XAUUSDm", fail_tf_codes: set[int] | None = None):
        self.requested_symbol = "XAUUSD"
        self.symbol = symbol
        self.fail_tf_codes = fail_tf_codes or set()

    def closed_bars(self, timeframe: int, count: int) -> list[dict]:
        if timeframe in self.fail_tf_codes:
            raise RuntimeError(f"模拟周期 {timeframe} 无历史数据")
        step_map = {30: 1800, 16385: 3600, 16408: 86400, 32769: 604800}
        step = step_map.get(timeframe, 3600)
        return _make_wave_mt5_bars(count=min(count, 220), step_sec=step)


class ChanlunEngineUnitTests(unittest.TestCase):
    def test_load_verifies_sha256_manifest(self):
        engine = EmbeddedChanlun()
        self.assertTrue(engine.load(), engine.error)
        st = engine.status()
        self.assertTrue(st["online"])
        self.assertEqual(st["engine_version"], "local-0.21.1")
        self.assertTrue(st["version"])

    def test_mt5_conversion_semantics_and_filtering(self):
        self.assertEqual(normalize_chanlun_timeframe("M30")["chanlun_tf"], "30m")
        self.assertEqual(normalize_chanlun_timeframe("H1")["chanlun_tf"], "60m")
        self.assertEqual(normalize_chanlun_timeframe("D1")["chanlun_tf"], "1d")
        self.assertEqual(normalize_chanlun_timeframe("W1")["chanlun_tf"], "1w")
        with self.assertRaises(ValueError):
            normalize_chanlun_timeframe("M5")

        raw = [
            {"time": 1735689600, "open": 100.0, "high": 105.0, "low": 98.0, "close": 102.0, "tick_volume": 10},
            # 重复时间戳：应丢弃
            {"time": 1735689600, "open": 102.0, "high": 104.0, "low": 101.0, "close": 103.0, "tick_volume": 5},
            # 非法高低价（high < close）：应丢弃
            {"time": 1735693200, "open": 102.0, "high": 101.0, "low": 99.0, "close": 103.0, "tick_volume": 5},
            {"time": 1735696800, "open": 102.0, "high": 108.0, "low": 101.0, "close": 107.0, "tick_volume": 15},
        ]
        bars_60m = convert_mt5_bars_to_chanlun(raw, "60m")
        self.assertEqual(len(bars_60m), 2)
        self.assertEqual(bars_60m[0]["timestamp"], "2025-01-01T00:00:00Z")
        self.assertEqual(bars_60m[1]["timestamp"], "2025-01-01T02:00:00Z")

        # 1d 使用 bar_close（+86400s）
        bars_1d = convert_mt5_bars_to_chanlun(
            [
                {"time": 1735689600, "open": 100.0, "high": 110.0, "low": 95.0, "close": 105.0},
                {"time": 1735776000, "open": 105.0, "high": 112.0, "low": 100.0, "close": 111.0},
            ],
            "1d",
        )
        self.assertEqual(bars_1d[0]["timestamp"], "2025-01-02T00:00:00Z")
        self.assertEqual(bars_1d[1]["timestamp"], "2025-01-03T00:00:00Z")

        ds1 = build_mt5_dataset("XAUUSDm", "60m", _make_wave_mt5_bars(60))
        ds2 = build_mt5_dataset("XAUUSDm", "60m", _make_wave_mt5_bars(61))
        ds_30m = build_mt5_dataset("XAUUSDm", "30m", _make_wave_mt5_bars(60, step_sec=1800))
        ds_1d = build_mt5_dataset("XAUUSDm", "1d", _make_wave_mt5_bars(60, step_sec=86400))
        self.assertNotEqual(ds1["id"], ds2["id"])
        self.assertRegex(ds1["id"], r"^[\w-]{1,90}$")
        self.assertEqual(ds1["timestamp_semantics"], "bar_open")
        # 同一品种不同周期必须共享完全一致的 source 字段，确保上游 research-core R.compatible() 通过
        self.assertEqual(ds1["source"], ds_30m["source"])
        self.assertEqual(ds1["source"], ds_1d["source"])


class ChanlunWebIntegrationTests(unittest.TestCase):
    def setUp(self):
        self.client = TestClient(web_app.app)
        self._patches = [
            mock.patch.object(web_app._users, "admin_must_change_password", return_value=False),
            mock.patch.object(web_app, "_license_gate_blocks", return_value=False),
            mock.patch.object(web_app, "_record_request_log", return_value=None),
        ]
        for p in self._patches:
            p.start()

    def tearDown(self):
        for p in reversed(self._patches):
            p.stop()

    def _auth_patch(self):
        return mock.patch.object(
            web_app._users,
            "validate_token",
            side_effect=lambda tok: "admin" if tok == "valid-token" else None,
        )

    def test_status_and_health(self):
        with self._auth_patch():
            self.client.cookies.set("openorders_session", "valid-token")
            resp = self.client.get("/api/chanlun/status")
            self.assertEqual(resp.status_code, 200)
            body = resp.json()
            self.assertTrue(body["online"])
            self.assertEqual(body["engine_version"], "local-0.21.1")

            health = self.client.get("/api/system/health")
            self.assertEqual(health.status_code, 200)
            self.assertTrue(health.json()["chanlun"])

    def test_static_auth_patching_and_path_traversal_protection(self):
        with self._auth_patch():
            # 未登录拦截
            self.client.cookies.clear()
            unauth = self.client.get("/chanlun-app/")
            self.assertEqual(unauth.status_code, 401)

            self.client.cookies.set("openorders_session", "valid-token")

            # /chanlun-app 重定向到 /chanlun-app/
            redir = self.client.get("/chanlun-app", follow_redirects=False)
            self.assertEqual(redir.status_code, 307)
            self.assertEqual(redir.headers["location"], "/chanlun-app/")

            # /chanlun 保留给 Vue SPA（不与内嵌研判台冲突）
            spa_dist = APP_ROOT / "frontend" / "dist"
            if (spa_dist / "index.html").is_file():
                with mock.patch.object(web_app, "_FRONTEND_DIR", spa_dist):
                    spa_resp = self.client.get("/chanlun", follow_redirects=False)
                    self.assertEqual(spa_resp.status_code, 200)
                    self.assertIn('<div id="app"></div>', spa_resp.text)

            # 补丁后的 index.html
            idx = self.client.get("/chanlun-app/")
            self.assertEqual(idx.status_code, 200)
            html = idx.text
            self.assertIn("openorders-mt5.css", html)
            self.assertIn("openorders-engine-client.js", html)
            self.assertIn("openorders-mt5-market.js", html)
            self.assertIn("openorders-bridge.js", html)
            self.assertNotIn("vendor/pyodide/", html)
            self.assertNotIn('src="app/engine-client.js', html)
            # MT5 行情适配器必须在 chan-product-runtime.js 之前加载，以便注册 window.ChanMarket
            self.assertLess(
                html.index("openorders-mt5-market.js"),
                html.index("chan-product-runtime.js"),
            )

            # 同源虚拟桥接脚本与 MT5 适配资源
            ec = self.client.get("/chanlun-app/openorders-engine-client.js")
            self.assertEqual(ec.status_code, 200)
            self.assertIn("window.LocalEngine", ec.text)
            self.assertIn("fallbackDigest", ec.text)
            self.assertIn("fallbackRandomUUID", ec.text)

            mm = self.client.get("/chanlun-app/openorders-mt5-market.js")
            self.assertEqual(mm.status_code, 200)
            self.assertIn("window.ChanMarket", mm.text)
            self.assertIn("/api/market/symbols", mm.text)

            css = self.client.get("/chanlun-app/openorders-mt5.css")
            self.assertEqual(css.status_code, 200)
            self.assertIn("text/css", css.headers.get("content-type", ""))
            self.assertIn(".mt5-combobox", css.text)
            self.assertIn(".oo-zoom-bar", css.text)

            br = self.client.get("/chanlun-app/openorders-bridge.js")
            self.assertEqual(br.status_code, 200)
            self.assertIn("openorders:import-mt5", br.text)
            self.assertIn("mt5AnalysisSymbol", br.text)
            self.assertIn("mt5AnalysisDropdown", br.text)
            self.assertIn("MT5 全部品种", br.text)
            self.assertIn("ooZoomBar", br.text)

            # 白名单内静态资源可正常访问
            term = self.client.get("/chanlun-app/app/terminal.js")
            self.assertEqual(term.status_code, 200)
            self.assertIn("ChanWorkbench", term.text)

            # 路径穿越与非白名单资源必须拒绝
            for bad in (
                "/chanlun-app/..%2Fopenorders/web/app.py",
                "/chanlun-app/not-in-manifest.js",
                "/chanlun-app/sw.js",
            ):
                r = self.client.get(bad)
                self.assertEqual(r.status_code, 404, f"expected 404 for {bad}, got {r.status_code}")

    def test_engine_protocol_snapshot_incremental_and_trace_pattern(self):
        bars = _make_wave_mt5_bars(160, step_sec=3600)
        ds = build_mt5_dataset("XAUUSD", "60m", bars)
        # 60m 为 bar_open 语义：最后一根 K 线的收盘可用时刻 = bar_open + 3600s
        from datetime import datetime, timedelta, timezone
        last_open = datetime.fromisoformat(ds["bars"][-1]["timestamp"].replace("Z", "+00:00"))
        as_of = (last_open + timedelta(seconds=3600)).astimezone(timezone.utc).isoformat().replace("+00:00", "Z")
        payload = {
            "meta": {
                "instrument_id": ds["instrument_id"],
                "timeframe": ds["timeframe"],
                "timestamp_semantics": ds["timestamp_semantics"],
                "adjustment": ds["adjustment"],
                "timezone": ds["timezone"],
            },
            "bars": ds["bars"],
            "structure_scope": "primary_model",
            "center_level": 0,
            "as_of": as_of,
        }

        with self._auth_patch():
            self.client.cookies.set("openorders_session", "valid-token")
            headers = {"X-Chanlun-Session": "test-sess-1"}

            # 1. 无状态 snapshot
            r_snap = self.client.post(
                "/api/chanlun/engine",
                json={"action": "snapshot", "payload": payload},
                headers=headers,
            )
            self.assertEqual(r_snap.status_code, 200, r_snap.text)
            snap_data = r_snap.json()
            self.assertTrue(snap_data["ok"])
            snap = snap_data["result"]
            self.assertEqual(snap["engine_version"], "local-0.21.1")
            self.assertGreater(len(snap.get("stroke_records") or []), 0)
            self.assertFalse(snap.get("strict_original", False))

            # 2. 有状态 incremental_snapshot -> session_ledger -> reset_session
            r_inc = self.client.post(
                "/api/chanlun/engine",
                json={"action": "incremental_snapshot", "payload": payload},
                headers=headers,
            )
            self.assertEqual(r_inc.status_code, 200, r_inc.text)
            inc_data = r_inc.json()
            self.assertTrue(inc_data["ok"])
            self.assertIn("audit", inc_data)

            r_ledger = self.client.post(
                "/api/chanlun/engine",
                json={"action": "session_ledger"},
                headers=headers,
            )
            self.assertEqual(r_ledger.status_code, 200)
            self.assertTrue(r_ledger.json()["ok"])

            r_reset = self.client.post(
                "/api/chanlun/engine",
                json={"action": "reset_session"},
                headers=headers,
            )
            self.assertEqual(r_reset.status_code, 200)
            self.assertTrue(r_reset.json()["ok"])

            # 3. 非法请求返回 400
            r_bad = self.client.post(
                "/api/chanlun/engine",
                json={"action": "nonexistent_action"},
                headers=headers,
            )
            self.assertEqual(r_bad.status_code, 400)
            self.assertFalse(r_bad.json()["ok"])

            # 4. 流式 trace_pattern（若存在 pattern 则真实核验，否则验证流式 NDJSON 协议帧）
            patterns = (snap.get("pattern_analysis") or {}).get("patterns") or []
            pattern_id = patterns[-1]["id"] if patterns else "missing-pattern-id"
            r_trace = self.client.post(
                "/api/chanlun/engine/trace-pattern",
                json={
                    "action": "trace_pattern",
                    "payload": payload,
                    "pattern_id": pattern_id,
                },
                headers=headers,
            )
            self.assertEqual(r_trace.status_code, 200)
            self.assertIn("application/x-ndjson", r_trace.headers.get("content-type", ""))
            lines = [json.loads(line) for line in r_trace.text.splitlines() if line.strip()]
            self.assertGreater(len(lines), 0)
            if patterns:
                self.assertEqual(lines[-1]["type"], "result")
            else:
                self.assertIn(lines[-1]["type"], ("result", "error"))

    def test_mt5_dataset_single_multi_and_analyze(self):
        fake_gw = _FakeMt5Gateway(symbol="XAUUSDm")
        with self._auth_patch(), mock.patch.object(web_app, "gateway", return_value=fake_gw):
            self.client.cookies.set("openorders_session", "valid-token")

            # 单周期数据集
            r_single = self.client.get(
                "/api/chanlun/mt5/dataset",
                params={"symbol": "XAUUSD", "timeframe": "H1", "count": 150, "multi": False},
            )
            self.assertEqual(r_single.status_code, 200, r_single.text)
            body = r_single.json()
            self.assertTrue(body["ok"])
            self.assertEqual(body["symbol"], "XAUUSDm")
            self.assertEqual(body["timeframe"], "60m")
            self.assertEqual(len(body["sources"]), 0)
            self.assertEqual(len(body["dataset"]["bars"]), 150)

            # 四周期一键导入
            r_multi = self.client.get(
                "/api/chanlun/mt5/dataset",
                params={"symbol": "XAUUSD", "timeframe": "60m", "count": 120, "multi": True},
            )
            self.assertEqual(r_multi.status_code, 200, r_multi.text)
            mbody = r_multi.json()
            self.assertEqual(len(mbody["sources"]), 3)
            all_tfs = {mbody["dataset"]["timeframe"]} | {s["timeframe"] for s in mbody["sources"]}
            self.assertEqual(all_tfs, set(CHANLUN_TF_SPECS.keys()))
            self.assertEqual(mbody["warnings"], [])

            # 服务端结构摘要接口（覆盖 30m / 60m / 1d / 1w）
            for tf in ("30m", "60m", "1d", "1w"):
                r_ana = self.client.get(
                    "/api/chanlun/mt5/analyze",
                    params={"symbol": "XAUUSD", "timeframe": tf, "count": 160},
                )
                self.assertEqual(r_ana.status_code, 200, f"{tf}: {r_ana.text}")
                ana = r_ana.json()
                self.assertEqual(ana["symbol"], "XAUUSDm")
                self.assertEqual(ana["timeframe"], tf)
                self.assertFalse(ana["order_authorized"])
                self.assertFalse(ana["strict_original"])
                self.assertGreater(ana["counts"]["strokes"], 0)
                self.assertGreater(ana["closed_bar_count"], 100)

        # 四周期部分失败容错测试（W1 拉取失败不应导致主图失败）
        partial_gw = _FakeMt5Gateway(symbol="XAUUSDm", fail_tf_codes={32769})
        with self._auth_patch(), mock.patch.object(web_app, "gateway", return_value=partial_gw):
            self.client.cookies.set("openorders_session", "valid-token")
            r_part = self.client.get(
                "/api/chanlun/mt5/dataset",
                params={"symbol": "XAUUSD", "timeframe": "60m", "count": 100, "multi": True},
            )
            self.assertEqual(r_part.status_code, 200, r_part.text)
            pbody = r_part.json()
            self.assertEqual(len(pbody["sources"]), 2)
            self.assertEqual(len(pbody["warnings"]), 1)
            self.assertIn("W1", pbody["warnings"][0])


if __name__ == "__main__":
    unittest.main()
