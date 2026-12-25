# -*- coding: utf-8 -*-
"""验证定时任务多选投递方式（会话/微信/邮件）的校验、持久化与执行投递逻辑。"""

from __future__ import annotations

import sqlite3
import sys
import unittest
from pathlib import Path
from unittest import mock

APP_ROOT = Path(__file__).resolve().parents[1]
if str(APP_ROOT) not in sys.path:
    sys.path.insert(0, str(APP_ROOT))

from openorders.application.errors import ServiceError
from openorders.application.scheduled_tasks import ScheduledTaskService
from openorders.application.weixin import WeixinService
from openorders.infrastructure.persistence import ef, schema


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


class ScheduledTasksMultiDeliveryTests(unittest.TestCase):
    def setUp(self):
        self.conn = _make_memory_db()
        self.proxy = _SharedConnProxy(self.conn)
        self.service = ScheduledTaskService(lambda: self.proxy)
        now = ef.utc_text()
        self.conn.execute(
            "INSERT INTO AiConversations (Id, UserName, Title, CreatedUtc)"
            " VALUES (1, '', '黄金早报会话', ?)",
            (now,),
        )
        self.conn.commit()

    def tearDown(self):
        self.conn.close()

    def test_create_with_multiple_deliveries_normalizes_order_and_dedups(self):
        created = self.service.create_task({
            "name": "早报提醒",
            "kind": "message",
            "prompt": "09:00 关注黄金开盘",
            "deliveries": ["email", "conversation", "weixin", "email"],
            "conversation_id": 1,
            "weixin_peer_id": "wx-user-1",
            "schedule": "0 9 * * *",
            "timezone": "Asia/Shanghai",
            "enabled": 1,
        })
        self.assertEqual(created["deliveries"], ["conversation", "weixin", "email"])
        self.assertEqual(created["delivery"], "conversation,weixin,email")

        # 局部更新 enabled 不应覆盖已选中的多渠道投递方式
        updated = self.service.update_task(created["id"], {"enabled": 0})
        self.assertEqual(updated["deliveries"], ["conversation", "weixin", "email"])
        self.assertEqual(updated["delivery"], "conversation,weixin,email")
        self.assertEqual(updated["enabled"], 0)

    def test_legacy_single_and_comma_string_delivery_compat(self):
        t1 = self.service.create_task({
            "name": "单渠道兼容",
            "kind": "message",
            "prompt": "hello",
            "delivery": "email",
            "schedule": "0 8 * * *",
        })
        self.assertEqual(t1["deliveries"], ["email"])
        self.assertEqual(t1["delivery"], "email")

        t2 = self.service.create_task({
            "name": "逗号串兼容",
            "kind": "message",
            "prompt": "hello2",
            "delivery": "email, weixin",
            "schedule": "0 8 * * *",
        })
        self.assertEqual(t2["deliveries"], ["weixin", "email"])
        self.assertEqual(t2["delivery"], "weixin,email")

    def test_validation_rejects_empty_or_invalid_delivery(self):
        with self.assertRaises(ServiceError) as ctx:
            self.service.create_task({
                "name": "空投递",
                "kind": "message",
                "prompt": "hello",
                "deliveries": [],
                "schedule": "0 9 * * *",
            })
        self.assertEqual(ctx.exception.status, 400)

        with self.assertRaises(ServiceError) as ctx2:
            self.service.create_task({
                "name": "非法投递",
                "kind": "message",
                "prompt": "hello",
                "deliveries": ["conversation", "sms"],
                "schedule": "0 9 * * *",
            })
        self.assertEqual(ctx2.exception.status, 400)

    def test_run_now_delivers_to_all_selected_channels(self):
        wx_calls = []
        email_calls = []
        self.service.weixin_sender = lambda task, text: (
            wx_calls.append((task["id"], task["weixin_peer_id"], text)) or (True, "")
        )
        self.service.email_sender = lambda task, text: (
            email_calls.append((task["id"], text)) or (True, "")
        )
        task = self.service.create_task({
            "name": "多渠道推送",
            "kind": "message",
            "prompt": "测试多选投递内容",
            "deliveries": ["conversation", "weixin", "email"],
            "conversation_id": 1,
            "weixin_peer_id": "wx-peer-42",
            "schedule": "0 9 * * *",
        })
        ran = self.service.run_now(task["id"])

        msgs = self.conn.execute(
            "SELECT Role, Content FROM AiMessages WHERE AiConversationId=1"
        ).fetchall()
        self.assertEqual(len(msgs), 1)
        self.assertEqual(msgs[0]["Role"], "assistant")
        self.assertIn("测试多选投递内容", msgs[0]["Content"])
        self.assertEqual(wx_calls, [(task["id"], "wx-peer-42", "测试多选投递内容")])
        self.assertEqual(email_calls, [(task["id"], "测试多选投递内容")])
        self.assertIn("已投递到会话", ran["last_result"])
        self.assertIn("已通过微信发送", ran["last_result"])
        self.assertIn("已通过邮件发送", ran["last_result"])

    def test_single_channel_failure_does_not_block_other_channels(self):
        email_calls = []

        def broken_wx(task, text):
            raise RuntimeError("wx timeout")

        self.service.weixin_sender = broken_wx
        self.service.email_sender = lambda task, text: (
            email_calls.append(text) or (True, "")
        )
        task = self.service.create_task({
            "name": "失败隔离",
            "kind": "message",
            "prompt": "隔离测试",
            "deliveries": ["conversation", "weixin", "email"],
            "conversation_id": 1,
            "schedule": "0 9 * * *",
        })
        ran = self.service.run_now(task["id"])

        msgs = self.conn.execute(
            "SELECT Content FROM AiMessages WHERE AiConversationId=1"
        ).fetchall()
        self.assertEqual(len(msgs), 1)
        self.assertEqual(email_calls, ["隔离测试"])
        self.assertIn("已投递到会话", ran["last_result"])
        self.assertIn("微信发送失败:wx timeout", ran["last_result"])
        self.assertIn("已通过邮件发送", ran["last_result"])

    def test_weixin_send_for_task_falls_back_to_allowed_user_id(self):
        self.conn.execute(
            "INSERT INTO WeixinAccounts (UserName, BotId, AllowedUserId,"
            " ProtectedToken, BaseUrl, Cursor, ProviderId, SkillId, Enabled,"
            " Generation, Status)"
            " VALUES ('admin', 'bot-1', 'wx-owner-9', 'plain',"
            " 'https://example.com', '', 0, NULL, 1, '1', 'ok')",
        )
        self.conn.commit()
        wx = WeixinService(lambda: self.proxy, None, lambda *a, **k: None)
        with mock.patch.object(wx, "send_direct", return_value=(True, "")) as m_send:
            ok, note = wx.send_for_task("", "", "hello")
        self.assertTrue(ok)
        self.assertEqual(note, "")
        m_send.assert_called_once_with("admin", "wx-owner-9", "hello")

    def test_weixin_send_for_task_returns_error_when_no_peer_and_no_allowed_user(self):
        self.conn.execute(
            "INSERT INTO WeixinAccounts (UserName, BotId, AllowedUserId,"
            " ProtectedToken, BaseUrl, Cursor, ProviderId, SkillId, Enabled,"
            " Generation, Status)"
            " VALUES ('admin', 'bot-1', '', 'plain',"
            " 'https://example.com', '', 0, NULL, 1, '1', 'ok')",
        )
        self.conn.commit()
        wx = WeixinService(lambda: self.proxy, None, lambda *a, **k: None)
        ok, note = wx.send_for_task("", "", "hello")
        self.assertFalse(ok)
        self.assertIn("缺少目标联系人", note)


if __name__ == "__main__":
    unittest.main()
