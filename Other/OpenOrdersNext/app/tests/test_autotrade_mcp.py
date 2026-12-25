# -*- coding: utf-8 -*-
"""验证大模型自动交易配置内置 MCP 工具、JSON-RPC 端点处理与 AssistantService 自动挂载。"""

from __future__ import annotations

import json
import sqlite3
import sys
import tempfile
import unittest
from datetime import timezone
from pathlib import Path
from unittest import mock

APP_ROOT = Path(__file__).resolve().parents[1]
if str(APP_ROOT) not in sys.path:
    sys.path.insert(0, str(APP_ROOT))

from openorders.application import assistant as assistant_mod
from openorders.application import autotrade_llm as llm_mod
from openorders.application import autotrade_mcp as mcp_mod
from openorders.application.errors import ServiceError
from openorders.domain import cron as cron_mod
from openorders.infrastructure.persistence import ai_configs, schema, sidecar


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


class _FakeGateway:
    def tick(self):
        return {"bid": 3600.0, "ask": 3600.2}

    def account(self):
        return {"balance": 5000.0, "equity": 5000.0, "margin_free": 4900.0}

    def positions(self):
        return []

    def closed_bars(self, tf, count):
        return []

    def symbol_info(self):
        return {"digits": 2}


class AutoTradeMcpTests(unittest.TestCase):
    def setUp(self):
        self.conn = _make_memory_db()
        self.tmp = tempfile.TemporaryDirectory()
        self.sidecar_db = Path(self.tmp.name) / "sidecar.db"
        self.sidecar_patch = mock.patch.object(
            sidecar, "DEFAULT_SIDECAR", self.sidecar_db
        )
        self.tz_patch = mock.patch.object(
            cron_mod, "get_tz", return_value=timezone.utc
        )
        self.sidecar_patch.start()
        self.tz_patch.start()

        self.provider1_id = ai_configs.create_provider(
            self.conn, "主网关", "https://example.test/v1", "sk-1", "gpt-main", True
        )
        ai_configs.set_provider_models(
            self.conn, self.provider1_id, ["gpt-main", "gpt-pro"]
        )
        self.provider2_id = ai_configs.create_provider(
            self.conn, "备用网关", "https://backup.test/v1", "sk-2", "claude-3", True
        )
        ai_configs.set_provider_models(
            self.conn, self.provider2_id, ["claude-3"]
        )
        self.skill1_id = ai_configs.create_skill(
            self.conn, "SMC 趋势策略", "你是严格的 SMC 决策引擎。", True
        )
        self.skill2_id = ai_configs.create_skill(
            self.conn, "黄金突破策略", "关注伦敦盘突破。", True
        )
        self.conn.commit()

        self.proxy = _SharedConnProxy(self.conn)
        self.autotrade = llm_mod.AutoTradeLlmService(
            lambda: self.proxy,
            lambda _sym: _FakeGateway(),
            lambda _req: "成功",
            lambda: True,
            lambda: True,
            lambda _text: None,
            lambda *_a, **_kw: 1,
            lambda *_a, **_kw: None,
            lambda *_a, **_kw: None,
        )
        self.mcp = mcp_mod.AutoTradeMcpService(
            self.autotrade,
            default_provider_lookup=lambda: self.provider1_id,
        )

    def tearDown(self):
        self.tz_patch.stop()
        self.sidecar_patch.stop()
        self.conn.close()
        self.tmp.cleanup()

    def test_options_and_crud_via_mcp_tools(self):
        opts = self.mcp.call_tool("autotrade_options", {})
        self.assertEqual(len(opts["providers"]), 2)
        self.assertEqual(opts["default_provider_id"], self.provider1_id)
        self.assertEqual(len(opts["skills"]), 2)
        self.assertIn(60, opts["allowed_cycle_minutes"])
        self.assertIn("H1", opts["allowed_timeframes"])

        # 按名称解析供应方与 Skill 新建配置（省略 provider 时自动使用 default_provider_id）
        created = self.mcp.call_tool(
            "autotrade_create",
            {
                "name": "黄金 H1 趋势",
                "symbol": "XAUUSD",
                "skill_name": "SMC 趋势策略",
                "model_name": "gpt-pro",
                "cycle_minutes": 120,
                "timeframes": ["H1", "H4"],
                "lot": 0.05,
                "stop_loss_distance": 12.5,
                "take_profit_distance": 25.0,
                "confidence_threshold": 0.7,
                "execution_mode": "approval",
                "enabled": True,
            },
        )
        self.assertTrue(created["created"])
        cfg = created["config"]
        self.assertEqual(cfg["provider_id"], self.provider1_id)
        self.assertEqual(cfg["skill_id"], self.skill1_id)
        self.assertEqual(cfg["model_name"], "gpt-pro")
        self.assertEqual(cfg["timeframes"], ["H1", "H4"])
        self.assertEqual(cfg["execution_mode"], "approval")
        self.assertEqual(cfg["enabled"], 1)

        # 列表过滤
        listed = self.mcp.call_tool("autotrade_list", {"keyword": "XAU"})
        self.assertEqual(listed["count"], 1)
        self.assertEqual(listed["configs"][0]["id"], cfg["id"])

        # 局部更新：只改止损与供应方，保留 lot/timeframes/execution_mode，且不兼容的旧模型名自动清空
        updated = self.mcp.call_tool(
            "autotrade_update",
            {
                "name": "黄金 H1 趋势",
                "new_name": "黄金 H1 趋势V2",
                "provider_name": "备用网关",
                "stop_loss_distance": 15.0,
            },
        )
        ucfg = updated["config"]
        self.assertEqual(ucfg["name"], "黄金 H1 趋势V2")
        self.assertEqual(ucfg["provider_id"], self.provider2_id)
        self.assertEqual(ucfg["model_name"], "")
        self.assertEqual(ucfg["stop_loss_distance"], 15.0)
        self.assertEqual(ucfg["lot"], 0.05)
        self.assertEqual(ucfg["timeframes"], ["H1", "H4"])
        self.assertEqual(ucfg["execution_mode"], "approval")

        # 启停切换不覆盖其他参数
        toggled = self.mcp.call_tool(
            "autotrade_toggle", {"name": "黄金 H1 趋势V2", "enabled": False}
        )
        self.assertFalse(toggled["enabled"])
        self.assertEqual(toggled["config"]["lot"], 0.05)

        # 读取详情
        detail = self.mcp.call_tool("autotrade_get", {"id": cfg["id"]})
        self.assertEqual(detail["config"]["name"], "黄金 H1 趋势V2")
        self.assertIsNone(detail["latest_log"])

        # 立即运行一轮并查询日志
        with mock.patch.object(
            llm_mod.llm_client,
            "chat_messages",
            return_value='{"action":"hold","confidence":0.5,"reason":"震荡观望"}',
        ), mock.patch.object(
            llm_mod, "fundamentals_text", return_value="（基本面测试）"
        ):
            ran = self.mcp.call_tool("autotrade_run_now", {"id": cfg["id"]})
        self.assertTrue(ran["ran"])
        self.assertEqual(ran["latest_log"]["outcome"], "hold")

        logs = self.mcp.call_tool("autotrade_logs", {"id": cfg["id"]})
        self.assertEqual(logs["total"], 1)
        self.assertEqual(logs["items"][0]["reason"], "震荡观望")

        # 恢复暂停
        self.conn.execute(
            "UPDATE AutoTradeConfigs SET AutoPaused=1, ConsecutiveFailures=3 WHERE Id=?",
            (cfg["id"],),
        )
        self.conn.commit()
        resumed = self.mcp.call_tool("autotrade_resume", {"id": cfg["id"]})
        self.assertTrue(resumed["resumed"])
        self.assertEqual(resumed["config"]["auto_paused"], 0)
        self.assertEqual(resumed["config"]["consecutive_failures"], 0)

        # 删除
        deleted = self.mcp.call_tool("autotrade_delete", {"id": cfg["id"]})
        self.assertTrue(deleted["deleted"])
        self.assertEqual(self.mcp.call_tool("autotrade_list", {})["count"], 0)

    def test_create_requires_skill_when_multiple_exist(self):
        with self.assertRaises(ServiceError) as ctx:
            self.mcp.call_tool(
                "autotrade_create",
                {"name": "缺少Skill", "symbol": "XAUUSD"},
            )
        self.assertIn("Skill", ctx.exception.message)

    def test_handle_rpc_protocol_and_assistant_mounting(self):
        status, body = self.mcp.handle_rpc({"jsonrpc": "2.0", "method": "notifications/initialized"})
        self.assertEqual(status, 202)
        self.assertIsNone(body)

        status, body = self.mcp.handle_rpc(
            {"jsonrpc": "2.0", "id": 1, "method": "initialize", "params": {}}
        )
        self.assertEqual(status, 200)
        self.assertEqual(body["result"]["serverInfo"]["name"], "OpenOrders.AutoTradeLlm")

        status, body = self.mcp.handle_rpc(
            {"jsonrpc": "2.0", "id": 2, "method": "tools/list"}
        )
        names = {t["name"] for t in body["result"]["tools"]}
        self.assertIn("autotrade_create", names)
        self.assertIn("autotrade_update", names)

        status, body = self.mcp.handle_rpc(
            {
                "jsonrpc": "2.0",
                "id": 3,
                "method": "tools/call",
                "params": {"name": "autotrade_list", "arguments": {}},
            }
        )
        self.assertFalse(body["result"]["isError"])
        parsed = json.loads(body["result"]["content"][0]["text"])
        self.assertEqual(parsed["count"], 0)

        # AssistantService 即使未配置任何外部 MCP，也自动挂载 autotrade_mcp 工具
        svc = assistant_mod.AssistantService(lambda: self.proxy)
        svc.autotrade_mcp = self.mcp
        toolset = svc._discover_mcp_toolset()
        self.assertIsNotNone(toolset)
        exposed_names = {t["function"]["name"] for t in toolset.openai_tools}
        self.assertTrue(names.issubset(exposed_names))
        text, is_err, server_name, raw_name = toolset.call("autotrade_options", {})
        self.assertFalse(is_err)
        self.assertEqual(raw_name, "autotrade_options")
        self.assertIn("主网关", text)


if __name__ == "__main__":
    unittest.main()
