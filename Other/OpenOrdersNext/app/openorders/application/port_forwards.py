# -*- coding: utf-8 -*-
"""
端口转发(应用服务,对应 .NET 版 PortForwardRule 直连转发):
规则 CRUD + asyncio 转发管理器(独立线程事件循环),启用的规则
监听 0.0.0.0:监听端口,双向转发到目标主机:端口。规则变更后
宿主调用 sync() 重新对齐监听集合;单条状态(监听中/错误/连接数)
供页面展示。
"""

from __future__ import annotations

import asyncio
import threading

from ..infrastructure.persistence import ef
from .errors import ServiceError


def _rule_public(row) -> dict:
    return {"id": row["Id"], "name": row["Name"],
            "listen_port": row["ListenPort"],
            "target_host": row["TargetHost"],
            "target_port": row["TargetPort"],
            "enabled": 1 if row["Enabled"] else 0,
            "remark": row["Remark"],
            "created_at": ef.utc_text(
                ef.parse_dt(row["CreatedUtc"]) or ef.utc_now()),
            "updated_at": ef.utc_text(
                ef.parse_dt(row["UpdatedUtc"]) or ef.utc_now())}


def validate_rule(payload: dict, existing: dict | None = None) -> dict:
    base = dict(existing) if existing else {}
    name = str(payload.get("name", base.get("name", ""))).strip()
    if not name:
        raise ServiceError("规则名称不能为空", 400)
    try:
        listen_port = int(payload.get("listen_port",
                                      base.get("listen_port", 0)))
        target_port = int(payload.get("target_port",
                                      base.get("target_port", 0)))
    except (TypeError, ValueError):
        raise ServiceError("端口必须是整数", 400)
    target_host = str(payload.get(
        "target_host", base.get("target_host", ""))).strip()
    if not (1 <= listen_port <= 65535):
        raise ServiceError("监听端口须在 1-65535 之间", 400)
    if not target_host:
        raise ServiceError("目标主机不能为空", 400)
    if not (1 <= target_port <= 65535):
        raise ServiceError("目标端口须在 1-65535 之间", 400)
    return {
        "name": name, "listen_port": listen_port,
        "target_host": target_host, "target_port": target_port,
        "enabled": bool(payload.get("enabled",
                                    base.get("enabled", True))),
        "remark": str(payload.get("remark", base.get("remark", ""))),
    }


class PortForwardService:
    def __init__(self, connect):
        self._connect = connect

    def list_rules(self) -> list[dict]:
        conn = self._connect()
        try:
            rows = conn.execute(
                "SELECT * FROM PortForwardRules ORDER BY Id").fetchall()
            return [_rule_public(r) for r in rows]
        finally:
            conn.close()

    def create_rule(self, payload: dict) -> dict:
        data = validate_rule(payload)
        conn = self._connect()
        try:
            dup = conn.execute(
                "SELECT Id FROM PortForwardRules WHERE ListenPort=?",
                (data["listen_port"],)).fetchone()
            if dup:
                raise ServiceError(
                    f"监听端口 {data['listen_port']} 已被其它规则占用", 400)
            cur = conn.execute(
                "INSERT INTO PortForwardRules (UserName, Name, ListenPort,"
                " TargetHost, TargetPort, Enabled, Remark, CreatedUtc,"
                " UpdatedUtc) VALUES ('', ?, ?, ?, ?, ?, ?, ?, ?)",
                (data["name"], data["listen_port"], data["target_host"],
                 data["target_port"], 1 if data["enabled"] else 0,
                 data["remark"], ef.utc_text(), ef.utc_text()))
            conn.commit()
            return {"id": cur.lastrowid, **data}
        finally:
            conn.close()

    def _get(self, conn, rule_id: int) -> dict:
        row = conn.execute(
            "SELECT * FROM PortForwardRules WHERE Id=?",
            (rule_id,)).fetchone()
        if row is None:
            raise ServiceError("转发规则不存在", 404)
        return _rule_public(row)

    def update_rule(self, rule_id: int, payload: dict) -> dict:
        conn = self._connect()
        try:
            existing = self._get(conn, rule_id)
            data = validate_rule(payload, existing)
            dup = conn.execute(
                "SELECT Id FROM PortForwardRules WHERE ListenPort=?"
                " AND Id<>?", (data["listen_port"], rule_id)).fetchone()
            if dup:
                raise ServiceError(
                    f"监听端口 {data['listen_port']} 已被其它规则占用", 400)
            conn.execute(
                "UPDATE PortForwardRules SET Name=?, ListenPort=?,"
                " TargetHost=?, TargetPort=?, Enabled=?, Remark=?,"
                " UpdatedUtc=? WHERE Id=?",
                (data["name"], data["listen_port"], data["target_host"],
                 data["target_port"], 1 if data["enabled"] else 0,
                 data["remark"], ef.utc_text(), rule_id))
            conn.commit()
            return {"id": rule_id, **data}
        finally:
            conn.close()

    def delete_rule(self, rule_id: int) -> None:
        conn = self._connect()
        try:
            self._get(conn, rule_id)
            conn.execute(
                "DELETE FROM PortForwardRules WHERE Id=?", (rule_id,))
            conn.commit()
        finally:
            conn.close()


async def _pipe(reader: asyncio.StreamReader,
                writer: asyncio.StreamWriter) -> None:
    try:
        while True:
            data = await reader.read(65536)
            if not data:
                break
            writer.write(data)
            await writer.drain()
    except (ConnectionError, asyncio.CancelledError):
        pass
    finally:
        try:
            writer.close()
        except Exception:
            pass


class ForwardManager:
    """在独立线程的事件循环里维护全部启用规则的监听。"""

    def __init__(self, service: PortForwardService, log):
        self._service = service
        self._log = log
        self._loop: asyncio.AbstractEventLoop | None = None
        self._thread: threading.Thread | None = None
        self._servers: dict[int, asyncio.Server] = {}
        self._states: dict[int, dict] = {}
        self._lock = threading.Lock()

    def start(self) -> None:
        if self._thread is not None:
            return
        self._thread = threading.Thread(target=self._run_loop,
                                        daemon=True)
        self._thread.start()

    def _run_loop(self) -> None:
        self._loop = asyncio.new_event_loop()
        asyncio.set_event_loop(self._loop)
        self._loop.run_until_complete(self._sync_async())
        self._loop.run_forever()

    def sync(self) -> None:
        if self._loop is not None:
            asyncio.run_coroutine_threadsafe(
                self._sync_async(), self._loop)

    async def _sync_async(self) -> None:
        rules = {r["id"]: r for r in self._service.list_rules()
                 if r["enabled"]}
        for rule_id in list(self._servers):
            if rule_id not in rules:
                self._servers.pop(rule_id).close()
                self._states[rule_id] = {"state": "stopped",
                                         "connections": 0, "error": ""}
        for rule_id, rule in rules.items():
            current = self._states.get(rule_id, {})
            signature = (rule["listen_port"], rule["target_host"],
                         rule["target_port"])
            if rule_id in self._servers and \
                    current.get("signature") == signature:
                continue
            if rule_id in self._servers:
                self._servers.pop(rule_id).close()
            try:
                server = await asyncio.start_server(
                    self._make_handler(rule),
                    "0.0.0.0", rule["listen_port"])
                self._servers[rule_id] = server
                self._states[rule_id] = {
                    "state": "listening", "connections": 0, "error": "",
                    "signature": signature}
            except Exception as e:
                self._states[rule_id] = {
                    "state": "error", "connections": 0,
                    "error": str(e), "signature": signature}
                self._log(
                    f"端口转发监听失败(规则 {rule['name']},"
                    f":{rule['listen_port']}):{e}", "warn")

    def _make_handler(self, rule: dict):
        rule_id = rule["id"]

        async def handle(reader, writer):
            state = self._states.get(rule_id)
            if state is not None:
                state["connections"] += 1
            try:
                target_reader, target_writer = await asyncio.open_connection(
                    rule["target_host"], rule["target_port"])
            except Exception:
                writer.close()
                return
            await asyncio.gather(
                _pipe(reader, target_writer),
                _pipe(target_reader, writer))

        return handle

    def states(self) -> dict[int, dict]:
        with self._lock:
            return {k: {"state": v.get("state", ""),
                        "connections": v.get("connections", 0),
                        "error": v.get("error", "")}
                    for k, v in self._states.items()}
