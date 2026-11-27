# -*- coding: utf-8 -*-
"""
AI 助手(应用服务,对应 .NET 版 AiAssistant 的对话核心):
多会话管理 + 多轮对话,直连旧库 AiConversations/AiMessages。
供应方取 AiConfigurations(Kind=provider,OpenAI 兼容);旧库的
会话没有供应方/模型绑定列(与 .NET 一致),每轮用第一个启用的
供应方,调用方可临时指定。历史按最近 40 条拼上下文。
BotSharp 式工具调用不在本期范围(供应方 muse2api 不支持
tool_calls)。
"""

from __future__ import annotations

from ..infrastructure import llm_client
from ..infrastructure.persistence import ai_configs, ef
from .errors import ServiceError

SYSTEM_PROMPT = (
    "你是 OpenOrders 交易系统的 AI 助手,熟悉黄金(XAUUSD)与外汇交易、"
    "MT5、策略配置与风险管理。回答用中文,简洁务实;涉及交易建议时"
    "明确标注不确定性与风险,不承诺收益。")

_HISTORY_LIMIT = 40


def _conversation_public(row, message_count=None,
                         last_content=None) -> dict:
    stamp = ef.utc_text(ef.parse_dt(row["CreatedUtc"]) or ef.utc_now())
    return {"id": row["Id"], "title": row["Title"],
            "provider_id": None, "model": "",
            "created_at": stamp, "updated_at": stamp,
            "message_count": message_count,
            "last_content": last_content}


class AssistantService:
    def __init__(self, connect):
        self._connect = connect

    # ---------- 会话 ----------

    def create_conversation(self, title: str = "",
                            provider_id=None, model: str = "") -> dict:
        conn = self._connect()
        try:
            cur = conn.execute(
                "INSERT INTO AiConversations (UserName, Title,"
                " CreatedUtc) VALUES ('', ?, ?)",
                ((title or "新对话").strip() or "新对话", ef.utc_text()))
            conn.commit()
            return self._get_conversation(conn, cur.lastrowid)
        finally:
            conn.close()

    def _get_conversation(self, conn, conversation_id: int) -> dict | None:
        row = conn.execute(
            "SELECT * FROM AiConversations WHERE Id=?",
            (conversation_id,)).fetchone()
        return _conversation_public(row) if row else None

    def list_conversations(self) -> list[dict]:
        conn = self._connect()
        try:
            rows = conn.execute(
                "SELECT c.*, (SELECT COUNT(*) FROM AiMessages m"
                " WHERE m.AiConversationId=c.Id) AS message_count,"
                " (SELECT Content FROM AiMessages m"
                "  WHERE m.AiConversationId=c.Id"
                "  ORDER BY m.Id DESC LIMIT 1)"
                " AS last_content FROM AiConversations c"
                " ORDER BY c.Id DESC").fetchall()
            return [_conversation_public(
                r, r["message_count"], r["last_content"]) for r in rows]
        finally:
            conn.close()

    def rename_conversation(self, conversation_id: int,
                            title: str) -> None:
        conn = self._connect()
        try:
            if self._get_conversation(conn, conversation_id) is None:
                raise ServiceError("会话不存在", 404)
            conn.execute(
                "UPDATE AiConversations SET Title=? WHERE Id=?",
                ((title or "").strip() or "新对话", conversation_id))
            conn.commit()
        finally:
            conn.close()

    def delete_conversation(self, conversation_id: int) -> None:
        conn = self._connect()
        try:
            conn.execute(
                "DELETE FROM AiMessages WHERE AiConversationId=?",
                (conversation_id,))
            conn.execute(
                "DELETE FROM AiConversations WHERE Id=?",
                (conversation_id,))
            conn.commit()
        finally:
            conn.close()

    def list_messages(self, conversation_id: int) -> list[dict]:
        conn = self._connect()
        try:
            if self._get_conversation(conn, conversation_id) is None:
                raise ServiceError("会话不存在", 404)
            rows = conn.execute(
                "SELECT * FROM AiMessages WHERE AiConversationId=?"
                " ORDER BY Id", (conversation_id,)).fetchall()
            return [{"id": r["Id"], "conversation_id": conversation_id,
                     "role": r["Role"], "content": r["Content"],
                     "created_at": ef.utc_text(
                         ef.parse_dt(r["CreatedUtc"]) or ef.utc_now())}
                    for r in rows]
        finally:
            conn.close()

    # ---------- 对话 ----------

    def _resolve_provider(self, conn, conversation: dict,
                          provider_id=None) -> dict:
        provider = (ai_configs.get_provider(conn, provider_id)
                    if provider_id else None)
        if provider is None:
            provider = ai_configs.first_enabled_provider(conn)
        if provider is None:
            raise ServiceError(
                "尚未配置 AI 供应方:请先在「AI 配置」里添加并启用一个", 400)
        if provider["api_key"] is None:
            raise ServiceError(
                "该供应方的密钥是 .NET 加密存储,新系统读不到:"
                "请在「AI 配置」里重新录入一次密钥", 400)
        return provider

    def send(self, conversation_id: int, content: str,
             provider_id=None, model: str = "") -> dict:
        content = (content or "").strip()
        if not content:
            raise ServiceError("消息内容不能为空", 400)
        conn = self._connect()
        try:
            conversation = self._get_conversation(conn, conversation_id)
            if conversation is None:
                raise ServiceError("会话不存在", 404)
            provider = self._resolve_provider(conn, conversation,
                                              provider_id)
            use_model = model or provider.get("model") or ""
            history = conn.execute(
                "SELECT Role, Content FROM AiMessages"
                " WHERE AiConversationId=? ORDER BY Id DESC LIMIT ?",
                (conversation_id, _HISTORY_LIMIT)).fetchall()
            messages = [{"role": "system", "content": SYSTEM_PROMPT}]
            for row in reversed(history):
                messages.append({"role": row["Role"],
                                 "content": row["Content"]})
            messages.append({"role": "user", "content": content})
            try:
                reply = llm_client.chat_messages(
                    provider["base_url"], provider["api_key"], use_model,
                    messages, timeout=120)
            except Exception as e:
                raise ServiceError(f"供应方调用失败:{e}", 502)
            stamp = ef.utc_text()
            cur = conn.execute(
                "INSERT INTO AiMessages (AiConversationId, Role,"
                " Content, CreatedUtc) VALUES (?, 'user', ?, ?)",
                (conversation_id, content, stamp))
            user_message = {"id": cur.lastrowid,
                            "conversation_id": conversation_id,
                            "role": "user", "content": content,
                            "created_at": stamp}
            cur = conn.execute(
                "INSERT INTO AiMessages (AiConversationId, Role,"
                " Content, CreatedUtc) VALUES (?, 'assistant', ?, ?)",
                (conversation_id, reply, stamp))
            assistant_message = {"id": cur.lastrowid,
                                 "conversation_id": conversation_id,
                                 "role": "assistant", "content": reply,
                                 "created_at": stamp}
            if conversation["title"] == "新对话":
                conn.execute(
                    "UPDATE AiConversations SET Title=? WHERE Id=?",
                    (content[:24], conversation_id))
            conn.commit()
            return {"user_message": user_message,
                    "assistant_message": assistant_message,
                    "provider": provider["name"], "model": use_model}
        finally:
            conn.close()
