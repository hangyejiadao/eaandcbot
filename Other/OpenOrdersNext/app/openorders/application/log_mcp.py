# -*- coding: utf-8 -*-
"""
日志 MCP(应用服务,对应 .NET 版 LogMcpController + LogMcpSettings,
提交 98ca4ba):POST /mcp/logs 的 Streamable HTTP JSON-RPC 端点,
工具 search_logs / get_log_detail,只读检索应用日志。

鉴权口径同 .NET:设置行存在时,开关关=远程全拒;回环请求免令牌;
远程须 Bearer 令牌(常量时间比较)。无设置行时仅回环可用。
本系统日志无独立异常列,exceptionsOnly 近似为只看 error 级别。
"""

from __future__ import annotations

import json
import secrets

from ..infrastructure.persistence import db as _db
from ..infrastructure.persistence import ef
from .errors import ServiceError

# 入参等级 -> 日志库 SerilogEvents 的 Serilog 等级名
_LEVEL_MAP = {
    "verbose": "Verbose", "debug": "Debug",
    "information": "Information", "info": "Information",
    "warning": "Warning", "warn": "Warning",
    "error": "Error", "fatal": "Fatal",
}

# SerilogEvents 等级名 -> 对外短名(与页面/旧口径一致)
_LEVEL_SHORT = {
    "Verbose": "info", "Debug": "debug", "Information": "info",
    "Warning": "warn", "Error": "error", "Fatal": "error",
}

_TOOLS = [
    {
        "name": "search_logs",
        "description": "按日期、等级、关键字检索应用日志(含异常日志),"
                       "按时间倒序返回分页结果;单条消息只给预览,"
                       "完整内容请再用 get_log_detail 按编号读取。",
        "inputSchema": {
            "type": "object",
            "properties": {
                "startDate": {"type": "string",
                              "description": "起始日期(yyyy-MM-dd),可省略"},
                "endDate": {"type": "string",
                            "description": "结束日期(yyyy-MM-dd),可省略"},
                "level": {"type": "string",
                          "description": "日志等级,可省略"},
                "search": {"type": "string",
                           "description": "在消息中匹配的关键字,可省略"},
                "exceptionsOnly": {"type": "boolean",
                                   "description": "是否只看异常(error)日志"},
                "pageNumber": {"type": "integer",
                               "description": "页码,从 1 开始,默认 1"},
                "pageSize": {"type": "integer",
                             "description": "每页条数,1-100,默认 20"},
            },
        },
    },
    {
        "name": "get_log_detail",
        "description": "按日志编号读取单条日志的完整内容。"
                       "编号来自 search_logs 的返回。",
        "inputSchema": {
            "type": "object",
            "properties": {
                "id": {"type": "integer", "description": "日志编号"},
            },
            "required": ["id"],
        },
    },
]


def generate_token() -> str:
    """生成新的访问令牌(64 位十六进制,同 .NET 版)。"""
    return secrets.token_hex(32)


def mask_token(token: str) -> str:
    if not token:
        return ""
    if len(token) <= 8:
        return "****"
    return token[:4] + "****" + token[-4:]


class LogMcpService:
    def __init__(self, connect, log_connect=None):
        self._connect = connect
        self._log_connect = log_connect or _db.connect_log

    # ---------- 设置 ----------

    def get_settings(self):
        conn = self._connect()
        try:
            row = conn.execute(
                "SELECT * FROM LogMcpSettings ORDER BY Id LIMIT 1"
            ).fetchone()
            if row is None:
                return None
            return {"enabled": bool(row["Enabled"]),
                    "access_token": row["AccessToken"],
                    "updated_at": ef.utc_text(
                        ef.parse_dt(row["UpdatedUtc"]) or ef.utc_now())}
        finally:
            conn.close()

    def get_settings_public(self) -> dict:
        row = self.get_settings()
        if row is None:
            return {"exists": False, "enabled": False,
                    "token_masked": "", "has_token": False,
                    "updated_at": ""}
        return {"exists": True, "enabled": bool(row["enabled"]),
                "token_masked": mask_token(row["access_token"]),
                "has_token": bool(row["access_token"]),
                "updated_at": row["updated_at"]}

    def client_json(self, base_url: str) -> str:
        """用真实令牌拼完整的客户端配置 JSON(供登录态管理员复制到
        MCP 客户端,同 .NET 版页面口径);未生成令牌时返回空串。
        base_url 为站点根地址(如 http://47.93.34.219/),端点路径
        固定 /mcp/logs。"""
        row = self.get_settings()
        if not row or not row["access_token"]:
            return ""
        config = {
            "mcpServers": {
                "openorders-logs": {
                    "url": base_url.rstrip("/") + "/mcp/logs",
                    "headers": {
                        "Authorization":
                            f"Bearer {row['access_token']}",
                    },
                },
            },
        }
        return json.dumps(config, ensure_ascii=False, indent=2)

    def save_settings(self, enabled: bool, token=None) -> dict:
        conn = self._connect()
        try:
            row = conn.execute(
                "SELECT * FROM LogMcpSettings ORDER BY Id LIMIT 1"
            ).fetchone()
            current = row["AccessToken"] if row else ""
            new_token = current if token is None else str(token)
            if row is None:
                conn.execute(
                    "INSERT INTO LogMcpSettings (Enabled, AccessToken,"
                    " UpdatedBy, UpdatedUtc) VALUES (?, ?, 'python', ?)",
                    (1 if enabled else 0, new_token, ef.utc_text()))
            else:
                conn.execute(
                    "UPDATE LogMcpSettings SET Enabled=?,"
                    " AccessToken=?, UpdatedBy='python', UpdatedUtc=?"
                    " WHERE Id=?",
                    (1 if enabled else 0, new_token, ef.utc_text(),
                     row["Id"]))
            conn.commit()
        finally:
            conn.close()
        return self.get_settings_public()

    def generate_and_save(self) -> str:
        token = generate_token()
        row = self.get_settings()
        self.save_settings(bool(row["enabled"]) if row else False, token)
        return token

    # ---------- 鉴权 ----------

    def authorize(self, is_loopback: bool, bearer: str) -> bool:
        if is_loopback:
            return True
        row = self.get_settings()
        if row is None or not row["enabled"] or not row["access_token"]:
            return False
        return secrets.compare_digest(bearer or "", row["access_token"])

    # ---------- JSON-RPC ----------

    def handle_rpc(self, payload: dict, is_loopback: bool,
                   bearer: str):
        """返回 (HTTP 状态码, 应答 dict|None)。通知类无应答(202)。"""
        method = payload.get("method", "")
        if "id" not in payload:
            return 202, None
        request_id = payload.get("id")
        if method in ("initialize", "ping", "tools/list", "tools/call") \
                and not self.authorize(is_loopback, bearer):
            return 401, {"jsonrpc": "2.0", "id": request_id,
                         "error": {"code": -32001,
                                   "message": "未授权:令牌无效或日志 MCP "
                                              "未启用"}}
        try:
            if method == "initialize":
                result = {
                    "protocolVersion": (payload.get("params") or {}).get(
                        "protocolVersion", "2025-03-26"),
                    "capabilities": {"tools": {}},
                    "serverInfo": {"name": "OpenOrders.Logs",
                                   "version": "1.0"},
                }
            elif method == "ping":
                result = {}
            elif method == "tools/list":
                result = {"tools": _TOOLS}
            elif method == "tools/call":
                result = self._call_tool(payload.get("params") or {})
            else:
                return 200, {"jsonrpc": "2.0", "id": request_id,
                             "error": {"code": -32601,
                                       "message": f"未知方法:{method}"}}
        except ServiceError as e:
            return 200, {"jsonrpc": "2.0", "id": request_id,
                         "error": {"code": -32602, "message": e.message}}
        return 200, {"jsonrpc": "2.0", "id": request_id, "result": result}

    def _call_tool(self, params: dict) -> dict:
        import json as _json
        name = params.get("name", "")
        args = params.get("arguments") or {}
        if name == "search_logs":
            data = self.search_logs(args)
        elif name == "get_log_detail":
            data = self.get_log_detail(args)
        else:
            raise ServiceError(f"未知工具:{name}", 400)
        return {"content": [{"type": "text",
                             "text": _json.dumps(data,
                                                 ensure_ascii=False)}],
                "isError": False}

    # ---------- 工具实现 ----------

    def search_logs(self, args: dict) -> dict:
        page = max(1, int(args.get("pageNumber") or 1))
        size = max(1, min(100, int(args.get("pageSize") or 20)))
        sql = "SELECT * FROM SerilogEvents WHERE 1=1"
        where: list = []
        start = str(args.get("startDate") or "")
        end = str(args.get("endDate") or "")
        if start:
            where.append(("Timestamp >= ?", f"{start} 00:00:00"))
        if end:
            where.append(("Timestamp <= ?", f"{end} 23:59:59"))
        level = str(args.get("level") or "").lower()
        if args.get("exceptionsOnly"):
            where.append(("Exception IS NOT NULL", None))
        elif level:
            where.append(("Level = ?", _LEVEL_MAP.get(level, level)))
        search = str(args.get("search") or "")
        if search:
            where.append(("Message LIKE ?", f"%{search}%"))
        for clause, _ in where:
            sql += f" AND {clause}"
        params = [v for _, v in where if v is not None]
        conn = self._log_connect()
        try:
            total = conn.execute(
                sql.replace("SELECT *", "SELECT COUNT(*) AS n"),
                params).fetchone()["n"]
            rows = conn.execute(
                sql + " ORDER BY Id DESC LIMIT ? OFFSET ?",
                params + [size, (page - 1) * size]).fetchall()
            items = [{
                "id": r["Id"], "time": r["Timestamp"],
                "level": _LEVEL_SHORT.get(r["Level"], "info"),
                "message": (r["Message"][:200] + "…")
                if len(r["Message"]) > 200 else r["Message"],
            } for r in rows]
            return {"total": total, "pageNumber": page, "pageSize": size,
                    "items": items}
        finally:
            conn.close()

    def get_log_detail(self, args: dict) -> dict:
        try:
            log_id = int(args.get("id"))
        except (TypeError, ValueError):
            raise ServiceError(
                "参数 id 必须是 search_logs 返回的正整数日志编号。", 400)
        conn = self._log_connect()
        try:
            row = conn.execute(
                "SELECT * FROM SerilogEvents WHERE Id=?", (log_id,)).fetchone()
            if row is None:
                raise ServiceError("日志不存在", 404)
            return {"id": row["Id"], "time": row["Timestamp"],
                    "level": _LEVEL_SHORT.get(row["Level"], "info"),
                    "message": row["Message"],
                    "exception": row["Exception"]}
        finally:
            conn.close()
