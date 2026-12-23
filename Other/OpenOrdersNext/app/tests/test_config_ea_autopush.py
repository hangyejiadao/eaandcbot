# -*- coding: utf-8 -*-
import asyncio
import json
import os
import sqlite3
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

APP_ROOT = Path(__file__).resolve().parents[1]
if str(APP_ROOT) not in sys.path:
    sys.path.insert(0, str(APP_ROOT))

from fastapi import HTTPException
from openorders.domain import ea_protocol as ea_proto
from openorders.domain.models import PositionSet, StrategySummary
from openorders.infrastructure.ea_ws_client import EaWsClient
from openorders.web import app as web_app


def _make_config_payload(is_active: bool) -> dict:
    return {
        "StopLossPoint": 800,
        "ProfitPoint": 1500,
        "PositionSet": {
            "IsFixedPosition": True,
            "IsPercentage": False,
            "FixedPositionValue": 0.1,
            "PercentageValue": 10,
        },
        "AddPositionAgainstTrend": {
            "IsActive": False,
            "AddPositionInterval": 600,
            "MaxAddPositionCount": 1,
            "StartPoint": 800,
        },
        "Strategies": [
            {
                "Id": 1,
                "StrategyName": "macd做多",
                "IsActive": is_active,
                "OrderType": 1,
                "CloseReverseOrder": True,
                "IsCloseBuy": True,
                "IsCloseSell": True,
                "TradeFrequency": 0,
                "PositionSet": {
                    "IsFixedPosition": True,
                    "IsPercentage": False,
                    "FixedPositionValue": 0.1,
                    "PercentageValue": 10,
                },
                "PositionAgainstTrend": {
                    "IsActive": False,
                    "AddPositionInterval": 600,
                    "MaxAddPositionCount": 1,
                    "StartPoint": 800,
                },
                "MacdCrossEntities": [
                    {
                        "IsActive": True,
                        "Fast_EMA_PERIOD": 12,
                        "SLOW_EMA_PERIOD": 26,
                        "MACD_SMA": 9,
                        "Applied_Price": 1,
                        "Time": 16385,
                    }
                ],
                "MacdZeroEntities": [],
                "RsiBreakEntity": [],
                "MaCrossEntity": [],
                "MaArrangeEntity": [],
            }
        ],
    }


def _create_temp_db(db_path: str):
    def _connect():
        conn = sqlite3.connect(db_path)
        conn.row_factory = sqlite3.Row
        return conn

    conn = _connect()
    conn.executescript(
        """
        CREATE TABLE SuperEaStrategyConfigs (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            UserName TEXT NOT NULL DEFAULT '',
            Symbol TEXT NOT NULL,
            StopLossPoint INTEGER NOT NULL DEFAULT 800,
            ProfitPoint INTEGER NOT NULL DEFAULT 1500,
            PositionIsFixedPosition INTEGER NOT NULL DEFAULT 0,
            PositionIsPercentage INTEGER NOT NULL DEFAULT 1,
            PositionFixedValue REAL NOT NULL DEFAULT 0,
            PositionPercentageValue INTEGER NOT NULL DEFAULT 10,
            AddAgainstTrendIsActive INTEGER NOT NULL DEFAULT 0,
            AddAgainstTrendInterval INTEGER NOT NULL DEFAULT 600,
            AddAgainstTrendMaxCount INTEGER NOT NULL DEFAULT 1,
            AddAgainstTrendStartPoint INTEGER NOT NULL DEFAULT 800,
            CreatedUtc TEXT NOT NULL DEFAULT '',
            UpdatedUtc TEXT NOT NULL DEFAULT ''
        );
        CREATE TABLE SuperEaStrategyEntries (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            ConfigId INTEGER NOT NULL,
            SortOrder INTEGER NOT NULL DEFAULT 0,
            StrategyId INTEGER NOT NULL DEFAULT 0,
            StrategyName TEXT NOT NULL DEFAULT '',
            IsActive INTEGER NOT NULL DEFAULT 0,
            CloseReverseOrder INTEGER NOT NULL DEFAULT 0,
            OrderType INTEGER NOT NULL DEFAULT 1,
            IsCloseBuy INTEGER NOT NULL DEFAULT 0,
            IsCloseSell INTEGER NOT NULL DEFAULT 0,
            TradeFrequency INTEGER NOT NULL DEFAULT 0,
            PositionIsFixedPosition INTEGER NOT NULL DEFAULT 0,
            PositionIsPercentage INTEGER NOT NULL DEFAULT 1,
            PositionFixedValue REAL NOT NULL DEFAULT 0,
            PositionPercentageValue INTEGER NOT NULL DEFAULT 10,
            AddAgainstTrendIsActive INTEGER NOT NULL DEFAULT 0,
            AddAgainstTrendInterval INTEGER NOT NULL DEFAULT 600,
            AddAgainstTrendMaxCount INTEGER NOT NULL DEFAULT 1,
            AddAgainstTrendStartPoint INTEGER NOT NULL DEFAULT 800,
            LineJson TEXT NOT NULL DEFAULT '{}',
            CreateTime TEXT NOT NULL DEFAULT '',
            RsiBreakJson TEXT NOT NULL DEFAULT '[]',
            MaArrangeJson TEXT NOT NULL DEFAULT '[]',
            MaCrossJson TEXT NOT NULL DEFAULT '[]',
            MacdZeroJson TEXT NOT NULL DEFAULT '[]',
            MacdCrossJson TEXT NOT NULL DEFAULT '[]'
        );
        """
    )
    conn.commit()
    conn.close()
    return _connect


class TestConfigEaAutoPush(unittest.TestCase):
    def test_save_enabled_pushes_and_disable_syncs_and_delete_clears(self):
        with tempfile.TemporaryDirectory() as tmpdir:
            connect = _create_temp_db(os.path.join(tmpdir, "test.db"))
            sent_requests: list[str] = []

            def fake_ea_send(req: str) -> str:
                sent_requests.append(req)
                return '{"Success":true,"Symbol":"XAUUSD","Strategies":1,"ActiveStrategies":1}'

            with mock.patch.object(web_app.db, "connect", side_effect=connect), \
                 mock.patch.object(web_app.db, "log", lambda *a, **kw: None), \
                 mock.patch.object(web_app, "ea_send", side_effect=fake_ea_send):
                # 1. 保存未启用策略 -> 不推送
                res0 = asyncio.run(web_app.put_config("xauusd", _make_config_payload(False)))
                self.assertTrue(res0["ok"])
                self.assertEqual(res0["active_strategies"], 0)
                self.assertFalse(res0["ea_push"]["attempted"])
                self.assertEqual(len(sent_requests), 0)

                # 2. 保存并启用策略 -> 自动推送到 SuperEa
                res1 = asyncio.run(web_app.put_config("xauusd", _make_config_payload(True)))
                self.assertTrue(res1["ok"])
                self.assertEqual(res1["active_strategies"], 1)
                self.assertTrue(res1["ea_push"]["attempted"])
                self.assertTrue(res1["ea_push"]["ok"])
                self.assertEqual(len(sent_requests), 1)
                header, body = sent_requests[0].split("\n", 1)
                self.assertEqual(header, "/api/SetStrategyConfig?Symbol=XAUUSD")
                parsed = json.loads(body)
                self.assertEqual(parsed["Strategies"][0]["StrategyName"], "macd做多")
                self.assertTrue(parsed["Strategies"][0]["IsActive"])

                # 3. 将已启用策略改为停用 -> 自动同步停用到 SuperEa
                res2 = asyncio.run(web_app.put_config("XAUUSD", _make_config_payload(False)))
                self.assertTrue(res2["ok"])
                self.assertEqual(res2["active_strategies"], 0)
                self.assertTrue(res2["ea_push"]["attempted"])
                self.assertTrue(res2["ea_push"]["ok"])
                self.assertEqual(len(sent_requests), 2)
                parsed2 = json.loads(sent_requests[1].split("\n", 1)[1])
                self.assertFalse(parsed2["Strategies"][0]["IsActive"])

                # 4. 删除配置 -> 自动推送空策略列表清理 SuperEa
                res3 = asyncio.run(web_app.delete_config("XAUUSD"))
                self.assertTrue(res3["ok"])
                self.assertTrue(res3["ea_push"]["attempted"])
                self.assertTrue(res3["ea_push"]["ok"])
                self.assertEqual(len(sent_requests), 3)
                parsed3 = json.loads(sent_requests[2].split("\n", 1)[1])
                self.assertEqual(parsed3["Strategies"], [])

    def test_save_succeeds_even_when_ea_offline(self):
        with tempfile.TemporaryDirectory() as tmpdir:
            connect = _create_temp_db(os.path.join(tmpdir, "test.db"))

            def offline_send(_req: str) -> str:
                raise HTTPException(503, "尚未连接 EA 的 WebSocket 服务")

            with mock.patch.object(web_app.db, "connect", side_effect=connect), \
                 mock.patch.object(web_app.db, "log", lambda *a, **kw: None), \
                 mock.patch.object(web_app, "ea_send", side_effect=offline_send):
                res = asyncio.run(web_app.put_config("XAUUSD", _make_config_payload(True)))
                self.assertTrue(res["ok"])
                self.assertEqual(res["active_strategies"], 1)
                self.assertTrue(res["ea_push"]["attempted"])
                self.assertFalse(res["ea_push"]["ok"])
                self.assertIn("尚未连接 EA", res["ea_push"]["message"])

                # 确认数据库已成功保存
                loaded = asyncio.run(web_app.get_config("XAUUSD"))
                self.assertEqual(len(loaded["config"]["Strategies"]), 1)
                self.assertTrue(loaded["config"]["Strategies"][0]["IsActive"])

    def test_toggle_config_active_enables_disables_and_syncs_ea(self):
        with tempfile.TemporaryDirectory() as tmpdir:
            connect = _create_temp_db(os.path.join(tmpdir, "test.db"))
            sent_requests: list[str] = []

            def fake_ea_send(req: str) -> str:
                sent_requests.append(req)
                return '{"Success":true,"Symbol":"XAUUSD"}'

            payload = _make_config_payload(False)
            # 放两个策略，验证总开关一次控制品种下所有策略
            second = json.loads(json.dumps(payload["Strategies"][0]))
            second["Id"] = 2
            second["StrategyName"] = "macd做空"
            second["OrderType"] = 2
            payload["Strategies"].append(second)

            with mock.patch.object(web_app.db, "connect", side_effect=connect), \
                 mock.patch.object(web_app.db, "log", lambda *a, **kw: None), \
                 mock.patch.object(web_app, "ea_send", side_effect=fake_ea_send):
                asyncio.run(web_app.put_config("XAUUSD", payload))
                listed0 = asyncio.run(web_app.list_configs())
                self.assertEqual(len(listed0), 1)
                self.assertFalse(listed0[0]["is_active"])
                self.assertEqual(len(sent_requests), 0)

                # 外层表格开关开启 -> 全部策略 IsActive=True 并推送给 SuperEa
                on_res = asyncio.run(web_app.toggle_config_active("xauusd", {"enabled": True}))
                self.assertTrue(on_res["ok"])
                self.assertTrue(on_res["is_active"])
                self.assertEqual(on_res["active_strategies"], 2)
                self.assertTrue(on_res["ea_push"]["attempted"])
                self.assertTrue(on_res["ea_push"]["ok"])
                self.assertEqual(len(sent_requests), 1)
                pushed_on = json.loads(sent_requests[0].split("\n", 1)[1])
                self.assertTrue(all(s["IsActive"] for s in pushed_on["Strategies"]))

                listed1 = asyncio.run(web_app.list_configs())
                self.assertTrue(listed1[0]["is_active"])

                # 外层表格开关关闭 -> 全部策略 IsActive=False 并同步给 SuperEa
                off_res = asyncio.run(web_app.toggle_config_active("XAUUSD", {"enabled": False}))
                self.assertTrue(off_res["ok"])
                self.assertFalse(off_res["is_active"])
                self.assertEqual(off_res["active_strategies"], 0)
                self.assertTrue(off_res["ea_push"]["attempted"])
                self.assertTrue(off_res["ea_push"]["ok"])
                self.assertEqual(len(sent_requests), 2)
                pushed_off = json.loads(sent_requests[1].split("\n", 1)[1])
                self.assertTrue(all(not s["IsActive"] for s in pushed_off["Strategies"]))

                listed2 = asyncio.run(web_app.list_configs())
                self.assertFalse(listed2[0]["is_active"])

                # 空策略品种不允许直接启动
                empty_payload = _make_config_payload(False)
                empty_payload["Strategies"] = []
                asyncio.run(web_app.put_config("EURUSD", empty_payload))
                with self.assertRaises(HTTPException) as ctx:
                    asyncio.run(web_app.toggle_config_active("EURUSD", {"enabled": True}))
                self.assertEqual(ctx.exception.status_code, 400)

    def test_ea_ws_event_disables_once_strategy_and_notifies_configs_ws(self):
        with tempfile.TemporaryDirectory() as tmpdir:
            connect = _create_temp_db(os.path.join(tmpdir, "test.db"))
            received_events: list[str] = []

            ws_client = EaWsClient(
                lambda: ("tok", "127.0.0.1", 5556),
                event_handler=received_events.append,
            )
            event_payload = json.dumps({
                "Event": "StrategyOnceTriggered",
                "Symbol": "XAUUSD",
                "TradeSymbol": "XAUUSD",
                "StrategyId": 1,
                "StrategyName": "macd做多",
                "IsActive": False,
                "RemainingActive": 0,
                "OrderTicket": 987654,
                "Reason": "MACD金叉(M30)",
            }, ensure_ascii=False)
            ws_client._dispatch(f"{ea_proto.EVENT_FRAME_ID}\n{event_payload}")
            self.assertEqual(received_events, [event_payload])

            with mock.patch.object(web_app.db, "connect", side_effect=connect), \
                 mock.patch.object(web_app.db, "log", lambda *a, **kw: None), \
                 mock.patch.object(web_app, "ea_send", lambda _r: '{"Success":true}'):
                asyncio.run(web_app.put_config("XAUUSD", _make_config_payload(True)))
                ver_before, _ = web_app._configs_state_snapshot()
                listed_before = asyncio.run(web_app.list_configs())
                self.assertTrue(listed_before[0]["is_active"])

                web_app._handle_ea_event(event_payload)

                ver_after, last_ev = web_app._configs_state_snapshot()
                self.assertGreater(ver_after, ver_before)
                self.assertIsNotNone(last_ev)
                self.assertEqual(last_ev["Event"], "StrategyOnceTriggered")
                self.assertEqual(last_ev["Symbol"], "XAUUSD")
                self.assertFalse(last_ev["IsActive"])

                listed_after = asyncio.run(web_app.list_configs())
                self.assertFalse(listed_after[0]["is_active"])
                self.assertFalse(listed_after[0]["strategies"][0]["is_active"])

    def test_defaults_fixed_lot_0_1_sl_1200_tp_3500(self):
        ps = PositionSet()
        self.assertTrue(ps.is_fixed)
        self.assertFalse(ps.is_percentage)
        self.assertAlmostEqual(ps.fixed_value, 0.1)
        summary = StrategySummary()
        self.assertEqual(summary.stop_loss_point, 1200)
        self.assertEqual(summary.profit_point, 3500)
        from_empty = StrategySummary.from_dict({})
        self.assertEqual(from_empty.stop_loss_point, 1200)
        self.assertEqual(from_empty.profit_point, 3500)
        self.assertTrue(from_empty.position_set.is_fixed)
        self.assertAlmostEqual(from_empty.position_set.fixed_value, 0.1)


if __name__ == "__main__":
    unittest.main()
