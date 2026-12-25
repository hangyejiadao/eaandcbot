# -*- coding: utf-8 -*-
"""
AI 定时任务(应用服务,直连旧库 AiScheduledTasks,Id 为 Guid):

  - 三类任务:ai(提示词经供应方生成)、mcp(调用 MCP 配置的工具)、
    message(纯文本,即「定时任务」);
  - 调度为五段 cron,按任务时区(默认 Asia/Shanghai)求下一次触发;
    落库统一存 UTC(NextRunUtc,与 .NET 同口径),服务内比较与展示
    再换算为服务器本地墙钟时间;
  - 投递支持多选(Delivery 列以逗号分隔保存,兼容旧单值):
    conversation 把结果作为消息追加进绑定会话(失败时追加
    role=error 消息,同 .NET);weixin/email 投递经宿主注入的
    weixin_sender / email_sender 钩子实际发送;
  - 宿主调度循环周期调用 tick();run_now 供页面手动执行。
"""

from __future__ import annotations

import json
import threading
import uuid
from datetime import datetime, timezone
from zoneinfo import ZoneInfo

from ..domain.cron import next_occurrence, validate_cron
from ..domain.tz import get_tz
from ..infrastructure import llm_client
from ..infrastructure.mcp_client import McpClient, McpError
from ..infrastructure.persistence import ai_configs, ef
from ..infrastructure.persistence.db import now_str
from .errors import ServiceError

_KINDS = ("ai", "mcp", "message")
_DELIVERIES = ("conversation", "weixin", "email")
_TIME_FORMAT = "%Y-%m-%d %H:%M:%S"
_LOCAL_TZ = datetime.now().astimezone().tzinfo


def _normalize_deliveries(raw, *, strict: bool = True) -> list[str]:
    """解析并规范化投递方式列表,兼容单值、逗号分隔字符串与数组。"""
    if raw is None:
        items = []
    elif isinstance(raw, (list, tuple, set)):
        items = [str(x).strip().lower() for x in raw if str(x).strip()]
    else:
        text = str(raw).strip()
        if not text:
            items = []
        elif text.startswith("["):
            try:
                parsed = json.loads(text)
                if isinstance(parsed, list):
                    items = [str(x).strip().lower() for x in parsed
                             if str(x).strip()]
                else:
                    items = [text.lower()]
            except ValueError:
                items = [p.strip().lower() for p in text.split(",")
                         if p.strip()]
        else:
            items = [p.strip().lower() for p in text.split(",")
                     if p.strip()]
    invalid = [x for x in items if x not in _DELIVERIES]
    if invalid and strict:
        raise ServiceError(
            "投递方式只能是 conversation / weixin / email", 400)
    selected = [d for d in _DELIVERIES if d in items]
    if not selected:
        if strict:
            raise ServiceError("请至少选择一种投递方式", 400)
        return ["conversation"]
    return selected


def _fmt(dt):
    return dt.strftime(_TIME_FORMAT) if dt else None


def _utc_to_local_text(value):
    moment = ef.parse_dt(value)
    if moment is None:
        return None
    return _fmt(moment.astimezone(_LOCAL_TZ).replace(tzinfo=None))


def _local_text_to_utc(local_text):
    if not local_text:
        return None
    naive = datetime.strptime(local_text, _TIME_FORMAT)
    aware = naive.replace(tzinfo=_LOCAL_TZ)
    return ef.utc_text(aware.astimezone(timezone.utc))


def _task_public(row) -> dict:
    schedule = row["Schedule"] or ""
    next_run = _utc_to_local_text(row["NextRunUtc"])
    deliveries = _normalize_deliveries(row["Delivery"], strict=False)
    return {
        "id": row["Id"], "name": row["Name"], "kind": row["Kind"],
        "prompt": row["Prompt"],
        "provider_id": row["ProviderId"] or None,
        "skill_id": row["SkillId"] or None,
        "conversation_id": row["ConversationId"] or None,
        "mcp_configuration_id": row["McpConfigurationId"],
        "mcp_tool": row["McpTool"],
        "mcp_arguments": row["McpArguments"] or "{}",
        "delivery": ",".join(deliveries),
        "deliveries": deliveries,
        "weixin_bot_id": row["WeixinBotId"] or "",
        "weixin_peer_id": row["WeixinPeerId"] or "",
        "schedule": schedule,
        # 单次任务:Schedule 为空,执行时间存 NextRunUtc,对外以
        # run_at 暴露(本地时间文本,与 .NET 单次任务同语义)
        "is_once": 0 if schedule else 1,
        "run_at": next_run if not schedule else None,
        "timezone": row["TimeZoneId"] or "Asia/Shanghai",
        "enabled": 1 if row["Enabled"] else 0,
        "status": row["Status"] or "scheduled",
        "last_run_at": _utc_to_local_text(row["LastRunUtc"]),
        "last_finished_at": _utc_to_local_text(row["LastFinishedUtc"]),
        "next_run_at": next_run,
        "last_result": row["LastResult"] or "",
        "last_error": row["LastError"] or "",
        "created_at": _utc_to_local_text(row["CreatedUtc"]) or "",
    }


class ScheduledTaskService:
    def __init__(self, connect):
        self._connect = connect
        # 投递钩子(宿主注入):fn(task, text) -> (成功, 说明)
        self.weixin_sender = None
        self.email_sender = None
        # 正在执行的任务登记:{task_id: 取消事件};取消只能标记:
        # 执行中的上游调用无法强行中断,执行返回后若事件已置位,
        # 结果被丢弃、不投递,任务置 cancelled(同 .NET 口径:
        # 「已开始的执行可能仍会完成」)。
        self._running: dict[str, threading.Event] = {}
        self._running_lock = threading.Lock()

    def _register_run(self, task_id: str) -> threading.Event:
        event = threading.Event()
        with self._running_lock:
            self._running[str(task_id)] = event
        return event

    def _unregister_run(self, task_id: str) -> None:
        with self._running_lock:
            self._running.pop(str(task_id), None)

    def is_running(self, task_id: str) -> bool:
        with self._running_lock:
            return str(task_id) in self._running

    # ---------- CRUD ----------

    def _get(self, conn, task_id):
        row = conn.execute(
            "SELECT * FROM AiScheduledTasks WHERE Id=?",
            (str(task_id),)).fetchone()
        return _task_public(row) if row else None

    def list_tasks(self, kind=""):
        conn = self._connect()
        try:
            if kind:
                rows = conn.execute(
                    "SELECT * FROM AiScheduledTasks WHERE Kind=?"
                    " ORDER BY CreatedUtc", (kind,)).fetchall()
            else:
                rows = conn.execute(
                    "SELECT * FROM AiScheduledTasks"
                    " ORDER BY CreatedUtc").fetchall()
            tasks = [_task_public(r) for r in rows]
            for task in tasks:
                task["running"] = 1 if self.is_running(
                    task["id"]) else 0
            return tasks
        finally:
            conn.close()

    def _validate(self, payload, base):
        def pick(key, default=""):
            if key in payload:
                return payload[key]
            return base[key] if base else default

        kind = str(pick("kind", "ai")).lower()
        if kind not in _KINDS:
            raise ServiceError("任务类型只能是 ai / mcp / message", 400)
        if "deliveries" in payload:
            raw_delivery = payload["deliveries"]
        elif "delivery" in payload:
            raw_delivery = payload["delivery"]
        elif base:
            raw_delivery = (base.get("deliveries")
                            or base.get("delivery") or "conversation")
        else:
            raw_delivery = "conversation"
        deliveries = _normalize_deliveries(raw_delivery, strict=True)
        delivery = ",".join(deliveries)
        schedule = str(pick("schedule", "")).strip()
        run_at = str(pick("run_at", "") or "").strip()
        if not schedule:
            # 单次任务(同 .NET:Schedule 为空即一次性执行):必须给
            # run_at(本地时间 "YYYY-MM-DD HH:MM:SS")
            if not run_at:
                raise ServiceError(
                    "周期任务请填写 cron 表达式(五段:分 时 日 月 周);"
                    "单次任务请填写执行时间 run_at", 400)
            try:
                datetime.strptime(run_at, _TIME_FORMAT)
            except ValueError:
                raise ServiceError(
                    "单次任务执行时间格式应为 YYYY-MM-DD HH:MM:SS",
                    400)
        else:
            try:
                validate_cron(schedule)
            except ValueError as e:
                raise ServiceError(str(e), 400)
        arguments = str(pick("mcp_arguments", "{}")) or "{}"
        try:
            json.loads(arguments)
        except ValueError:
            raise ServiceError("MCP 参数必须是合法 JSON", 400)
        if kind == "mcp" and not str(pick("mcp_tool", "")).strip():
            raise ServiceError("MCP 类任务必须填写工具名", 400)
        if kind in ("ai", "message") and not str(pick("prompt", "")).strip():
            raise ServiceError("提示词/消息内容必填", 400)
        return {
            "name": str(pick("name", "")),
            "kind": kind,
            "prompt": str(pick("prompt", "")),
            "provider_id": pick("provider_id", None),
            "skill_id": pick("skill_id", None),
            "conversation_id": pick("conversation_id", None),
            "mcp_configuration_id": pick("mcp_configuration_id", None),
            "mcp_tool": str(pick("mcp_tool", "")),
            "mcp_arguments": arguments,
            "delivery": delivery,
            "deliveries": deliveries,
            "weixin_bot_id": str(pick("weixin_bot_id", "")),
            "weixin_peer_id": str(pick("weixin_peer_id", "")),
            "schedule": schedule,
            "run_at": run_at if not schedule else "",
            "timezone": str(pick("timezone", "Asia/Shanghai"))
            or "Asia/Shanghai",
            "enabled": 1 if pick("enabled", 1) else 0,
        }

    def _next_run(self, fields):
        if not fields["enabled"]:
            return None
        if not fields["schedule"]:
            # 单次任务:下一次运行就是 run_at 本身(本地时间文本)
            return fields.get("run_at") or None
        nxt = next_occurrence(fields["schedule"], datetime.now(
            get_tz(fields["timezone"])), fields["timezone"])
        if nxt is None:
            return None
        return _fmt(nxt.astimezone().replace(tzinfo=None))

    def create_task(self, payload):
        fields = self._validate(payload, None)
        task_id = str(uuid.uuid4())
        dedup_key = str(payload.get("deduplication_key") or "").strip() or task_id
        conn = self._connect()
        try:
            conn.execute(
                "INSERT INTO AiScheduledTasks (Id, UserName, Delivery,"
                " WeixinBotId, WeixinPeerId, Name, Kind,"
                " ConversationId, ProviderId, SkillId, Prompt,"
                " McpConfigurationId, McpTool, McpArguments, Schedule,"
                " TimeZoneId, NextRunUtc, Enabled, Status,"
                " DeduplicationKey, CreatedUtc) VALUES (?, '', ?, ?,"
                " ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?,"
                " 'scheduled', ?, ?)",
                (task_id, fields["delivery"], fields["weixin_bot_id"]
                 or None, fields["weixin_peer_id"] or None,
                 fields["name"], fields["kind"],
                 fields["conversation_id"] or 0,
                 fields["provider_id"] or 0, fields["skill_id"] or None,
                 fields["prompt"],
                 fields["mcp_configuration_id"], fields["mcp_tool"],
                 fields["mcp_arguments"], fields["schedule"],
                 fields["timezone"],
                 _local_text_to_utc(self._next_run(fields)),
                 fields["enabled"], dedup_key, ef.utc_text()))
            conn.commit()
            return self._get(conn, task_id)
        finally:
            conn.close()

    def update_task(self, task_id, payload):
        conn = self._connect()
        try:
            base = self._get(conn, task_id)
            if base is None:
                raise ServiceError("任务不存在", 404)
            fields = self._validate(payload, base)
            conn.execute(
                "UPDATE AiScheduledTasks SET Delivery=?,"
                " WeixinBotId=?, WeixinPeerId=?, Name=?, Kind=?,"
                " ConversationId=?, ProviderId=?, SkillId=?, Prompt=?,"
                " McpConfigurationId=?, McpTool=?, McpArguments=?,"
                " Schedule=?, TimeZoneId=?, NextRunUtc=?, Enabled=?"
                " WHERE Id=?",
                (fields["delivery"], fields["weixin_bot_id"] or None,
                 fields["weixin_peer_id"] or None, fields["name"],
                 fields["kind"], fields["conversation_id"] or 0,
                 fields["provider_id"] or 0, fields["skill_id"] or None,
                 fields["prompt"],
                 fields["mcp_configuration_id"], fields["mcp_tool"],
                 fields["mcp_arguments"], fields["schedule"],
                 fields["timezone"],
                 _local_text_to_utc(self._next_run(fields)),
                 fields["enabled"], str(task_id)))
            conn.commit()
            return self._get(conn, task_id)
        finally:
            conn.close()

    def delete_task(self, task_id):
        conn = self._connect()
        try:
            conn.execute("DELETE FROM AiScheduledTasks WHERE Id=?",
                         (str(task_id),))
            conn.commit()
        finally:
            conn.close()

    # ---------- 执行 ----------

    def _execute(self, conn, task):
        """执行一次,返回 (结果文本, 错误文本)。"""
        kind = task["kind"]
        if kind == "message":
            return task["prompt"], ""
        if kind == "ai":
            provider = None
            if task["provider_id"]:
                provider = ai_configs.get_provider(
                    conn, task["provider_id"])
            if provider is None:
                provider = ai_configs.first_enabled_provider(conn)
            if provider is None:
                return "", "尚未配置 AI 供应方"
            if provider["api_key"] is None:
                return "", "供应方密钥是 .NET 加密存储,请先重录"
            messages = []
            if task.get("skill_id"):
                skill = ai_configs.get_skill(conn, task["skill_id"])
                if skill and skill["content"]:
                    messages.append({"role": "system",
                                     "content": skill["content"]})
            messages.append({"role": "user", "content": task["prompt"]})
            try:
                reply = llm_client.chat_messages(
                    provider["base_url"], provider["api_key"],
                    provider["model"], messages, timeout=120)
                return reply, ""
            except Exception as e:
                return "", f"供应方调用失败:{e}"
        # kind == mcp
        config = None
        if task["mcp_configuration_id"]:
            config = ai_configs.get_mcp_config(
                conn, task["mcp_configuration_id"])
        if config is None:
            config = ai_configs.first_enabled_mcp(conn)
        if config is None:
            return "", "尚未配置 MCP"
        if config["token"] is None:
            return "", "MCP 令牌是 .NET 加密存储,请先重录"
        try:
            client = McpClient(config["url"], config["token"])
            text, is_error = client.call_tool(
                task["mcp_tool"],
                json.loads(task["mcp_arguments"] or "{}"))
            if is_error:
                return "", f"MCP 工具返回错误:{text[:300]}"
            return text, ""
        except McpError as e:
            return "", f"MCP 调用失败:{e}"
        except ValueError:
            return "", "MCP 参数 JSON 不合法"

    def _deliver(self, conn, task, result, error):
        """按多选投递渠道逐一投递执行结果,返回汇总说明(拼进 last_result 展示)。"""
        deliveries = _normalize_deliveries(
            task.get("deliveries") or task.get("delivery"), strict=False)
        text = error or result
        notes: list[str] = []
        for channel in deliveries:
            if channel == "conversation":
                cid = task["conversation_id"]
                if not cid:
                    notes.append("未绑定会话,结果仅记录")
                    continue
                exists = conn.execute(
                    "SELECT Id FROM AiConversations WHERE Id=?",
                    (cid,)).fetchone()
                if exists is None:
                    notes.append("绑定会话不存在,结果仅记录")
                    continue
                stamp = ef.utc_text()
                if error:
                    conn.execute(
                        "INSERT INTO AiMessages (AiConversationId, Role,"
                        " Content, CreatedUtc) VALUES (?, 'error', ?, ?)",
                        (cid, f"定时任务「{task['name']}」:{error}", stamp))
                else:
                    conn.execute(
                        "INSERT INTO AiMessages (AiConversationId, Role,"
                        " Content, CreatedUtc) VALUES (?, 'assistant', ?,"
                        " ?)",
                        (cid, f"【定时任务「{task['name']}」】\n{result}",
                         stamp))
                notes.append("已投递到会话")
            elif channel == "weixin":
                if self.weixin_sender is None:
                    notes.append("微信投递未接入,结果仅记录")
                    continue
                try:
                    ok, note = self.weixin_sender(task, text)
                    notes.append(
                        "已通过微信发送" if ok else f"微信发送失败:{note}")
                except Exception as e:
                    notes.append(f"微信发送失败:{e}")
            elif channel == "email":
                if self.email_sender is None:
                    notes.append("邮件投递未配置,结果仅记录")
                    continue
                try:
                    ok, note = self.email_sender(task, text)
                    notes.append(
                        "已通过邮件发送" if ok else f"邮件发送失败:{note}")
                except Exception as e:
                    notes.append(f"邮件发送失败:{e}")
        return "；".join(notes)

    def run_now(self, task_id):
        cancel_event = self._register_run(task_id)
        conn = self._connect()
        try:
            task = self._get(conn, task_id)
            if task is None:
                raise ServiceError("任务不存在", 404)
            conn.execute(
                "UPDATE AiScheduledTasks SET Status='running',"
                " LastRunUtc=? WHERE Id=?",
                (ef.utc_text(), str(task_id)))
            conn.commit()
            result, error = self._execute(conn, task)
            if cancel_event.is_set():
                # 执行期间被取消:结果丢弃、不投递(标记取消语义)
                conn.execute(
                    "UPDATE AiScheduledTasks SET LastFinishedUtc=?,"
                    " LastError=?, Status='cancelled', Enabled=0,"
                    " NextRunUtc=NULL WHERE Id=?",
                    (ef.utc_text(),
                     "任务已取消:执行在取消前已开始,本次结果已丢弃",
                     str(task_id)))
                conn.commit()
                return self._get(conn, task_id)
            note = self._deliver(conn, task, result, error)
            if task["is_once"]:
                # 单次任务执行完即结束:停用并置 completed
                conn.execute(
                    "UPDATE AiScheduledTasks SET LastFinishedUtc=?,"
                    " LastResult=?, LastError=?, Status=?, Enabled=0,"
                    " NextRunUtc=NULL WHERE Id=?",
                    (ef.utc_text(),
                     (result[:2000] + f"（{note}）") if result else "",
                     error[:500],
                     "error" if error else "completed",
                     str(task_id)))
            else:
                fields = {"schedule": task["schedule"],
                          "timezone": task["timezone"],
                          "enabled": task["enabled"],
                          "run_at": task["run_at"]}
                conn.execute(
                    "UPDATE AiScheduledTasks SET LastFinishedUtc=?,"
                    " LastResult=?, LastError=?, Status=?,"
                    " NextRunUtc=? WHERE Id=?",
                    (ef.utc_text(),
                     (result[:2000] + f"（{note}）") if result else "",
                     error[:500], "error" if error else "scheduled",
                     _local_text_to_utc(self._next_run(fields)),
                     str(task_id)))
            conn.commit()
            return self._get(conn, task_id)
        finally:
            conn.close()
            self._unregister_run(task_id)

    def cancel_task(self, task_id):
        """取消任务(同 .NET CancelAsync 口径):停用、状态置
        cancelled、清除下次运行;正在执行的只能标记——其上游调用
        无法强行中断,执行返回后结果会被丢弃、不投递。"""
        with self._running_lock:
            event = self._running.get(str(task_id))
        if event is not None:
            event.set()
        conn = self._connect()
        try:
            task = self._get(conn, task_id)
            if task is None:
                raise ServiceError("任务不存在", 404)
            if task["status"] == "running" and event is not None:
                # 等 run_now 收尾写回 cancelled 状态,这里先返回现状
                return task
            conn.execute(
                "UPDATE AiScheduledTasks SET Enabled=0,"
                " Status='cancelled', NextRunUtc=NULL WHERE Id=?",
                (str(task_id),))
            conn.commit()
            return self._get(conn, task_id)
        finally:
            conn.close()

    def get_result(self, task_id):
        """执行结果查看(同 .NET GET {id}/result):最近一次的完整
        结果/错误与运行状态。"""
        conn = self._connect()
        try:
            task = self._get(conn, task_id)
            if task is None:
                raise ServiceError("任务不存在", 404)
            task["running"] = 1 if self.is_running(task_id) else 0
            return {"id": task["id"], "name": task["name"],
                    "status": task["status"],
                    "running": task["running"],
                    "last_run_at": task["last_run_at"],
                    "last_finished_at": task["last_finished_at"],
                    "next_run_at": task["next_run_at"],
                    "result": task["last_result"],
                    "error": task["last_error"]}
        finally:
            conn.close()

    def recover_interrupted(self):
        """启动恢复(同 .NET RecoverInterruptedAsync):上次进程退出
        时残留 running 的任务复位——周期任务重排下一次,单次任务
        若时间已过直接置 completed。"""
        conn = self._connect()
        try:
            rows = conn.execute(
                "SELECT * FROM AiScheduledTasks WHERE Status='running'"
            ).fetchall()
            for row in rows:
                task = _task_public(row)
                if task["is_once"]:
                    conn.execute(
                        "UPDATE AiScheduledTasks SET Status='completed',"
                        " Enabled=0, NextRunUtc=NULL WHERE Id=?",
                        (task["id"],))
                else:
                    fields = {"schedule": task["schedule"],
                              "timezone": task["timezone"],
                              "enabled": task["enabled"],
                              "run_at": task["run_at"]}
                    conn.execute(
                        "UPDATE AiScheduledTasks SET Status='scheduled',"
                        " NextRunUtc=? WHERE Id=?",
                        (_local_text_to_utc(self._next_run(fields)),
                         task["id"]))
            conn.commit()
            return len(rows)
        finally:
            conn.close()

    def tick(self):
        """执行全部到期任务,返回执行个数(宿主调度循环周期调用)。"""
        conn = self._connect()
        try:
            rows = conn.execute(
                "SELECT Id, NextRunUtc FROM AiScheduledTasks"
                " WHERE Enabled=1 AND NextRunUtc IS NOT NULL").fetchall()
        finally:
            conn.close()
        now = ef.utc_now()
        due = [r["Id"] for r in rows
               if (ef.parse_dt(r["NextRunUtc"]) or now) <= now]
        for task_id in due:
            try:
                self.run_now(task_id)
            except Exception:
                pass  # 单个任务异常不影响其他任务与主循环
        return len(due)
