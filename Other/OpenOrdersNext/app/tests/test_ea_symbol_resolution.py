# -*- coding: utf-8 -*-
"""验证带经纪商后缀品种（如 XAUUSD -> XAUUSDm）在自动交易、审批下单、手动下单与批量改单中的解析一致性。"""

from __future__ import annotations

import asyncio
import os
import sqlite3
import sys
import tempfile
import types
import unittest
from datetime import timezone
from pathlib import Path
from unittest import mock

APP_ROOT = Path(__file__).resolve().parents[1]
if str(APP_ROOT) not in sys.path:
    sys.path.insert(0, str(APP_ROOT))

from openorders.application import autotrade_llm as llm_mod
from openorders.application.trade_approvals import TradeApprovalService
from openorders.domain import cron as cron_mod
from openorders.infrastructure.mt5_gateway import Mt5Gateway
from openorders.infrastructure.persistence import ai_configs, schema, sidecar
from openorders.web import app as web_app


def _make_memory_db() -> sqlite3.Connection:
    conn = sqlite3.connect(":memory:")
    conn.row_factory = sqlite3.Row
    for ddl in schema.SCHEMA_DDL:
        conn.execute(ddl)
    conn.commit()
    return conn


class _SharedConnProxy:
    def __init__(self, conn: sqlite3.Connection):
        self._conn = conn

    def __getattr__(self, name):
        return getattr(self._conn, name)

    def close(self):
        return None


class _SuffixedGateway:
    def __init__(self, resolved_symbol: str = "XAUUSDm"):
        self.requested_symbol = "XAUUSD"
        self.symbol = resolved_symbol

    def tick(self):
        return {"bid": 3644.8, "ask": 3645.0}

    def account(self):
        return {"balance": 5000.0, "equity": 5000.0, "margin_free": 5000.0}

    def positions(self):
        return []

    def closed_bars(self, tf, count):
        return []

    def symbol_info(self):
        return {"digits": 3}


class EaSymbolResolutionTests(unittest.TestCase):
    def test_mt5_gateway_resolves_case_insensitive_exact_match_before_suffix(self):
        sym_m = types.SimpleNamespace(name="XAUUSDm", select=True)

        class _FakeMt5:
            def initialize(self, **kwargs):
                return True

            def terminal_info(self):
                return object()

            def account_info(self):
                return types.SimpleNamespace(login=1, balance=100, equity=100, margin_free=100, server="Exness")

            def symbol_select(self, symbol, enable):
                return symbol == "XAUUSDm"

            def symbols_get(self):
                return [sym_m]

        with mock.patch("openorders.infrastructure.mt5_gateway._load_mt5", return_value=_FakeMt5()):
            gw_upper = Mt5Gateway("XAUUSDM")
            gw_upper.connect()
            self.assertEqual(gw_upper.symbol, "XAUUSDm")

            gw_base = Mt5Gateway("XAUUSD")
            gw_base.connect()
            self.assertEqual(gw_base.symbol, "XAUUSDm")

    def test_autotrade_llm_uses_resolved_gateway_symbol_for_ea_order_and_record(self):
        conn = _make_memory_db()
        tmp = tempfile.TemporaryDirectory()
        try:
            sidecar_db = Path(tmp.name) / "sidecar.db"
            provider_id = ai_configs.create_provider(
                conn, "测试网关", "https://example.test/v1", "sk-test",
                "gpt-test", True)
            skill_id = ai_configs.create_skill(
                conn, "测试Skill", "给出交易方向 JSON", True)
            conn.commit()

            ea_requests = []
            recorded = []
            notified = []

            def _record_writer(_conn, **kwargs):
                recorded.append(kwargs)
                return 42

            proxy = _SharedConnProxy(conn)
            svc = llm_mod.AutoTradeLlmService(
                lambda: proxy,
                lambda _sym: _SuffixedGateway("XAUUSDm"),
                lambda req: (ea_requests.append(req), "开空单成功")[1],
                lambda: True,
                lambda: True,
                lambda text: notified.append(text),
                _record_writer,
                lambda *_a, **_kw: None,
                lambda *_a, **_kw: None,
            )

            with mock.patch.dict(os.environ, {"OPENORDERS_SIDECAR_DB": str(sidecar_db)}), \
                 mock.patch.object(cron_mod, "get_tz", return_value=timezone.utc), \
                 mock.patch.object(
                     llm_mod.llm_client,
                     "chat_messages",
                     return_value='{"action":"sell","confidence":0.75,"reason":"看跌结构"}',
                 ), \
                 mock.patch.object(llm_mod, "fundamentals_text", return_value="（基本面测试）"):
                created = svc.create_config("admin", {
                    "name": "黄金测试",
                    "symbol": "XAUUSD",
                    "provider_id": provider_id,
                    "model_name": "gpt-test",
                    "skill_id": skill_id,
                    "cycle_minutes": 60,
                    "timeframes": ["H1"],
                    "lot": 0.01,
                    "stop_loss_distance": 12,
                    "take_profit_distance": 0,
                    "confidence_threshold": 0.6,
                    "enabled": True,
                    "execution_mode": "direct",
                })
                ok = svc.run_now(created["id"])
                latest = svc.latest_log(created["id"])

            self.assertTrue(ok)
            self.assertEqual(latest["outcome"], "executed")
            self.assertEqual(len(ea_requests), 1)
            self.assertTrue(ea_requests[0].startswith("/api/Sell?Symbol=XAUUSDm&Lot=0.01&Sl=3656.8"))
            self.assertEqual(recorded[0]["symbol"], "XAUUSDm")
            self.assertIn("XAUUSDm", notified[0])
        finally:
            conn.close()
            tmp.cleanup()

    def test_trade_approval_approve_uses_resolved_gateway_symbol(self):
        tmp = tempfile.TemporaryDirectory()
        try:
            sidecar_db = Path(tmp.name) / "sidecar.db"
            main_conn = _make_memory_db()
            proxy = _SharedConnProxy(main_conn)
            ea_requests = []
            recorded = []

            with mock.patch.dict(os.environ, {"OPENORDERS_SIDECAR_DB": str(sidecar_db)}):
                svc = TradeApprovalService(
                    sidecar_connect=sidecar.connect,
                    main_connect=lambda: proxy,
                    gateway_factory=lambda _sym: _SuffixedGateway("XAUUSDm"),
                    ea_send=lambda req: (ea_requests.append(req), "开空单成功")[1],
                    record_writer=lambda _conn, **kw: (recorded.append(kw), 7)[1],
                    direction_validator=lambda *_a, **_kw: None,
                    log=lambda *_a, **_kw: None,
                )
                created = svc.create_from_autotrade(
                    config_id=1,
                    config_name="黄金1H趋势",
                    symbol="XAUUSD",
                    timeframe="H1",
                    direction="sell",
                    lot=0.01,
                    entry=3644.8,
                    stop_loss=3656.8,
                    take_profit=0.0,
                    sl_distance=12.0,
                    tp_distance=0.0,
                    confidence=0.75,
                    reason="测试审批",
                    digits=3,
                    tick={"bid": 3644.8, "ask": 3645.0},
                )
                res = svc.approve(created["id"], "admin", {})

            self.assertEqual(res["status"], "approved")
            self.assertEqual(len(ea_requests), 1)
            self.assertIn("Symbol=XAUUSDm", ea_requests[0])
            self.assertEqual(recorded[0]["symbol"], "XAUUSDm")
            main_conn.close()
        finally:
            tmp.cleanup()

    def test_web_trade_order_and_batch_tpsl_resolve_ea_symbol(self):
        conn = _make_memory_db()
        proxy = _SharedConnProxy(conn)
        ea_requests = []
        gw = _SuffixedGateway("XAUUSDm")
        try:
            with mock.patch.object(web_app.db, "connect", return_value=proxy), \
                 mock.patch.object(web_app.db, "log", lambda *_a, **_kw: None), \
                 mock.patch.object(web_app, "gateway", return_value=gw), \
                 mock.patch.object(
                     web_app,
                     "ea_send",
                     side_effect=lambda req: (ea_requests.append(req), "开空单成功")[1],
                 ):
                order_res = asyncio.run(web_app.trade_order({
                    "symbol": "XAUUSD",
                    "direction": "sell",
                    "volume": 0.01,
                    "sl": 3656.8,
                }))
                batch_res = asyncio.run(web_app.ea_batch_tpsl({
                    "symbol": "XAUUSD",
                    "direction": "sell",
                    "stop_loss_price": 3660.0,
                }))

            self.assertTrue(order_res["success"])
            self.assertIn("Symbol=XAUUSDm", ea_requests[0])
            self.assertIn('"Symbol": "XAUUSDm"', batch_res["request"])
            row = conn.execute("SELECT Symbol, EaRequest FROM TradeOrderRecords ORDER BY Id DESC LIMIT 1").fetchone()
            self.assertEqual(row["Symbol"], "XAUUSDm")
            self.assertIn("Symbol=XAUUSDm", row["EaRequest"])
        finally:
            conn.close()


if __name__ == "__main__":
    unittest.main()
