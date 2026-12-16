# -*- coding: utf-8 -*-
import os
import sqlite3
import sys
import tempfile
import types
import unittest
from pathlib import Path
from unittest import mock

APP_ROOT = Path(__file__).resolve().parents[1]
if str(APP_ROOT) not in sys.path:
    sys.path.insert(0, str(APP_ROOT))

from openorders.application.accounts import Mt5AccountService
from openorders.application.license import LicenseService, run_license_monitor_loop
from openorders.infrastructure.mt5_gateway import Mt5Gateway
from openorders.web import app as web_app


class _FakeSymbol:
    def __init__(self, name: str, select: bool = False):
        self.name = name
        self.select = select


class _FakeMt5:
    POSITION_TYPE_BUY = 0
    POSITION_TYPE_SELL = 1

    def __init__(self):
        self.init_calls = []
        self.selected = set()
        self.available_symbols = {"XAUUSD.c": _FakeSymbol("XAUUSD.c", select=True)}
        self.login = 76020157
        self.server = "Wisuno-MT5"
        self.balance = 21859.95
        self.connected = True

    def initialize(self, **kwargs):
        self.init_calls.append(kwargs)
        self.connected = True
        return True

    def shutdown(self):
        self.connected = False

    def last_error(self):
        return (0, "ok")

    def terminal_info(self):
        return object() if self.connected else None

    def account_info(self):
        if not self.connected:
            return None
        return types.SimpleNamespace(
            login=self.login,
            balance=self.balance,
            equity=self.balance,
            margin_free=self.balance,
            server=self.server,
        )

    def symbol_select(self, symbol: str, enable: bool):
        if symbol in self.available_symbols:
            if enable:
                self.selected.add(symbol)
            return True
        return False

    def symbols_get(self):
        return list(self.available_symbols.values())

    def symbol_info(self, symbol: str):
        if symbol not in self.available_symbols:
            return None
        return types.SimpleNamespace(
            point=0.01,
            digits=2,
            trade_contract_size=1.0,
            volume_min=0.01,
            volume_max=500.0,
            volume_step=0.01,
            trade_stops_level=10,
        )

    def positions_get(self, symbol: str | None = None):
        if not self.connected:
            return None
        if symbol == "XAUUSD.c":
            return [
                types.SimpleNamespace(
                    ticket=101,
                    symbol="XAUUSD.c",
                    type=self.POSITION_TYPE_BUY,
                    volume=0.1,
                    price_open=3660.0,
                    price_current=3661.0,
                    sl=0.0,
                    tp=0.0,
                    profit=10.0,
                    magic=0,
                    comment="",
                    time=1700000000,
                )
            ]
        return []


class TestMt5GatewayPortableAndSuffix(unittest.TestCase):
    def test_connect_passes_portable_and_resolves_broker_suffix(self):
        fake = _FakeMt5()
        fake.connected = False
        with mock.patch.dict(os.environ, {"MT5_PORTABLE": "1", "OPENORDERS_MT5_TERMINAL_PATH": r"C:\MT5\terminal64.exe"}), \
             mock.patch("openorders.infrastructure.mt5_gateway._load_mt5", return_value=fake):
            gw = Mt5Gateway("XAUUSD")
            gw.connect()

        self.assertEqual(
            fake.init_calls,
            [{"path": r"C:\MT5\terminal64.exe", "portable": True}],
        )
        self.assertEqual(gw.symbol, "XAUUSD.c")
        self.assertEqual(gw.account()["login"], 76020157)
        positions = gw.positions()
        self.assertEqual(len(positions), 1)
        self.assertEqual(positions[0]["symbol"], "XAUUSD.c")

    def test_account_connect_does_not_require_symbol_match(self):
        fake = _FakeMt5()
        fake.available_symbols = {"EURUSD": _FakeSymbol("EURUSD", select=True)}
        with mock.patch("openorders.infrastructure.mt5_gateway._load_mt5", return_value=fake):
            gw = Mt5Gateway("XAUUSD")
            gw.connect(require_symbol=False)
            self.assertEqual(gw.account()["login"], 76020157)

    def test_account_switch_updates_resolved_symbol(self):
        fake = _FakeMt5()
        with mock.patch("openorders.infrastructure.mt5_gateway._load_mt5", return_value=fake):
            gw = Mt5Gateway("XAUUSD")
            gw.connect()
            self.assertEqual(gw.symbol, "XAUUSD.c")

            # Switch to standard account with exact XAUUSD and without XAUUSD.c
            fake.login = 76013474
            fake.available_symbols = {"XAUUSD": _FakeSymbol("XAUUSD", select=True)}
            self.assertEqual(gw.account()["login"], 76013474)
            self.assertEqual(gw.positions(), [])
            self.assertEqual(gw.symbol, "XAUUSD")


class TestMcpAccountParsing(unittest.TestCase):
    def test_fetch_terminal_account_parses_nested_account_payload(self):
        nested_payload = (
            '{"account": {"server": "Wisuno-MT5", "login": "76020157"}, '
            '"terminal": {"build": 6308}}'
        )

        class _StubMcp:
            def __init__(self, url, token):
                pass

            def list_tools(self):
                return [{"name": "get_trading_account_info"}]

            def call_tool(self, name, args):
                return nested_payload, False

        svc = Mt5AccountService(lambda: None, lambda: {"connected": False}, lambda *a: None)
        with mock.patch("openorders.application.accounts.McpClient", _StubMcp):
            info, err = svc.fetch_terminal_account({"url": "http://127.0.0.1:22346/mcp", "token": "tok"})

        self.assertEqual(err, "")
        self.assertEqual(info, {"login": "76020157", "server": "Wisuno-MT5"})

    def test_fetch_terminal_account_keeps_flat_payload_support(self):
        class _StubMcp:
            def __init__(self, url, token):
                pass

            def list_tools(self):
                return [{"name": "get_trading_account_info"}]

            def call_tool(self, name, args):
                return '{"login": 123456, "server": "Demo"}', False

        svc = Mt5AccountService(lambda: None, lambda: {"connected": False}, lambda *a: None)
        with mock.patch("openorders.application.accounts.McpClient", _StubMcp):
            info, err = svc.fetch_terminal_account({"url": "http://127.0.0.1:22346/mcp", "token": "tok"})

        self.assertEqual(err, "")
        self.assertEqual(info, {"login": "123456", "server": "Demo"})


class _StopLoop(BaseException):
    pass


class TestLicenseMonitorAccountSwitch(unittest.TestCase):
    def _make_db(self, db_path: str):
        def _connect():
            conn = sqlite3.connect(db_path)
            conn.row_factory = sqlite3.Row
            return conn

        conn = _connect()
        conn.execute(
            """
            CREATE TABLE IF NOT EXISTS LicenseSettings (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ProtectedLicenseKey TEXT,
                TradingAccount TEXT,
                ApplicationName TEXT,
                AppKey TEXT,
                StartDate TEXT,
                ExpireDate TEXT,
                LastVerifiedUtc TEXT,
                LastVerifySucceeded INTEGER,
                LastVerifyMessage TEXT,
                UpdatedBy TEXT,
                UpdatedUtc TEXT
            )
            """
        )
        conn.commit()
        conn.close()
        return _connect

    def test_monitor_detects_account_switch_before_hourly_interval(self):
        with tempfile.TemporaryDirectory() as tmpdir:
            db_path = os.path.join(tmpdir, "test.db")
            connect = self._make_db(db_path)
            svc = LicenseService(connect)
            accounts = ["76013474", "76013474", "76020157"]
            idx = {"n": 0}
            verified_accounts = []

            def fake_provider():
                i = min(idx["n"], len(accounts) - 1)
                idx["n"] += 1
                return accounts[i]

            def fake_post(url, payload):
                verified_accounts.append(payload["account"])
                return {
                    "Success": True,
                    "Message": "授权有效",
                    "Data": {
                        "ApplicationName": "大模型智能交易",
                        "AppKey": "13",
                        "StartDate": "2026-11-08",
                        "ExpireDate": "2027-01-11",
                    },
                }

            sleep_calls = {"n": 0}

            def fake_sleep(_sec):
                sleep_calls["n"] += 1
                if sleep_calls["n"] >= 5:
                    raise _StopLoop()

            with mock.patch("openorders.application.license._post_json", side_effect=fake_post), \
                 mock.patch("openorders.application.license.time.sleep", side_effect=fake_sleep):
                with self.assertRaises(_StopLoop):
                    run_license_monitor_loop(svc, fake_provider, lambda *a: None, poll_seconds=0.01)

            # Checked once at startup (76013474), skipped repeat (76013474), and immediately checked switch (76020157)
            self.assertEqual(verified_accounts, ["76013474", "76020157"])
            self.assertEqual(svc.get_status()["trading_account"], "76020157")


class TestWebAppFallbackAndGateway(unittest.TestCase):
    def test_current_terminal_login_falls_back_to_gateway_when_mcp_empty(self):
        fake = _FakeMt5()
        fake.login = 76020157
        web_app._gateways.clear()
        with mock.patch.object(web_app._accounts, "resolve_mcp_config", return_value=None), \
             mock.patch("openorders.infrastructure.mt5_gateway._load_mt5", return_value=fake):
            self.assertEqual(web_app._current_terminal_login(), "76020157")
        web_app._gateways.clear()

    def test_gateway_account_connect_then_positions_resolves_suffix(self):
        fake = _FakeMt5()
        web_app._gateways.clear()
        with mock.patch("openorders.infrastructure.mt5_gateway._load_mt5", return_value=fake):
            acct = web_app.gateway("XAUUSD", require_symbol=False).account()
            self.assertEqual(acct["login"], 76020157)
            positions = web_app.gateway("XAUUSD", require_symbol=True).positions()
            self.assertEqual(len(positions), 1)
            self.assertEqual(positions[0]["symbol"], "XAUUSD.c")
        web_app._gateways.clear()


if __name__ == "__main__":
    unittest.main()
