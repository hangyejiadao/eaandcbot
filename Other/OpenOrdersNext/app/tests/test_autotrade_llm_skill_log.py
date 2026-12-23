# -*- coding: utf-8 -*-
"""验证大模型自动交易运行日志记录并解析本次使用的 Skill 与 System 提示词。"""

from __future__ import annotations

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

from openorders.application import autotrade_llm as mod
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
    """让业务代码调用 close() 时不关闭内存库连接，便于测试断言。"""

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


class AutoTradeLlmSkillLogTests(unittest.TestCase):
    def test_format_and_parse_log_context_roundtrip(self):
        raw = mod._format_log_context(
            {"id": 7, "name": "[自动交易] SMC+威科夫结构下单决策"},
            {"id": 6, "name": "网关A"},
            "gpt-6.3-astra",
            "你是SMC决策引擎\n\n你只负责判断方向",
            "品种：XAUUSD\nBid=3600",
        )
        parsed = mod._parse_log_context(raw)
        self.assertEqual(parsed["skill_name"], "[自动交易] SMC+威科夫结构下单决策")
        self.assertEqual(parsed["skill_id"], 7)
        self.assertEqual(parsed["model_info"], "网关A / gpt-6.3-astra")
        self.assertEqual(parsed["system_prompt"], "你是SMC决策引擎\n\n你只负责判断方向")
        self.assertEqual(parsed["user_context"], "品种：XAUUSD\nBid=3600")

    def test_parse_legacy_log_context_without_skill_header(self):
        legacy = "你正在执行一次自动交易决策。\n品种：XAUUSD"
        parsed = mod._parse_log_context(legacy)
        self.assertEqual(parsed["skill_name"], "")
        self.assertIsNone(parsed["skill_id"])
        self.assertEqual(parsed["model_info"], "")
        self.assertEqual(parsed["system_prompt"], "")
        self.assertEqual(parsed["user_context"], legacy)

    def test_run_once_persists_skill_and_system_prompt_in_run_log(self):
        conn = _make_memory_db()
        tmp = tempfile.TemporaryDirectory()
        try:
            sidecar_db = Path(tmp.name) / "sidecar.db"
            provider_id = ai_configs.create_provider(
                conn, "测试网关", "https://example.test/v1", "sk-test",
                "gpt-test", True)
            skill_content = "你是严格的 SMC 结构分析交易模型，只做高胜率边缘位置。"
            skill_id = ai_configs.create_skill(
                conn, "[自动交易] SMC测试策略", skill_content, True)
            conn.commit()

            proxy = _SharedConnProxy(conn)
            svc = mod.AutoTradeLlmService(
                lambda: proxy,
                lambda _sym: _FakeGateway(),
                lambda _req: "成功",
                lambda: True,
                lambda: True,
                lambda _text: None,
                lambda *_a, **_kw: 1,
                lambda *_a, **_kw: None,
                lambda *_a, **_kw: None,
            )

            captured_messages = []

            def _fake_chat(base_url, api_key, model, messages, timeout=120):
                captured_messages.extend(messages)
                return '{"action":"hold","confidence":0.40,"reason":"区间中部观望"}'

            with mock.patch.object(sidecar, "DEFAULT_SIDECAR", sidecar_db), \
                 mock.patch.object(cron_mod, "get_tz", return_value=timezone.utc), \
                 mock.patch.object(mod.llm_client, "chat_messages", side_effect=_fake_chat), \
                 mock.patch.object(mod, "fundamentals_text", return_value="（基本面测试）"):
                created = svc.create_config("admin", {
                    "name": "黄金测试",
                    "symbol": "XAUUSD",
                    "provider_id": provider_id,
                    "model_name": "gpt-test",
                    "skill_id": skill_id,
                    "cycle_minutes": 60,
                    "timeframes": ["H1"],
                    "lot": 0.01,
                    "stop_loss_distance": 10,
                    "take_profit_distance": 20,
                    "confidence_threshold": 0.6,
                    "enabled": True,
                    "execution_mode": "direct",
                })
                ok = svc.run_now(created["id"])
                logs = svc.list_logs(created["id"], 1, 10)["items"]

            self.assertTrue(ok)
            self.assertEqual(len(captured_messages), 2)
            self.assertEqual(captured_messages[0]["role"], "system")
            self.assertIn(skill_content, captured_messages[0]["content"])

            self.assertEqual(len(logs), 1)
            item = logs[0]
            self.assertEqual(item["skill_name"], "[自动交易] SMC测试策略")
            self.assertEqual(item["skill_id"], skill_id)
            self.assertEqual(item["model_info"], "测试网关 / gpt-test")
            self.assertEqual(item["system_prompt"], captured_messages[0]["content"])
            self.assertEqual(item["user_context"], captured_messages[1]["content"])
            self.assertIn("=== 使用的 Skill ===", item["context_text"])
            self.assertIn(skill_content, item["context_text"])
        finally:
            conn.close()
            tmp.cleanup()


if __name__ == "__main__":
    unittest.main()
