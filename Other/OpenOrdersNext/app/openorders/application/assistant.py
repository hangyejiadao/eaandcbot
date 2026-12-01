# -*- coding: utf-8 -*-
"""
AI 助手(应用服务,对应 .NET 版 AiAssistant 的对话核心):
多会话管理 + 多轮对话,直连旧库 AiConversations/AiMessages。
供应方取 AiConfigurations(Kind=provider,OpenAI 兼容);旧库的
会话没有供应方/模型绑定列(与 .NET 一致),每轮用第一个启用的
供应方,调用方可临时指定。历史按最近 40 条拼上下文。

批次③补齐:
  - 附件:上传暂存后随消息发送(attachments 模块),图片按
    AiProviderModels.Multimodal 标记门控,组装 OpenAI 兼容的
    image_url 多模态消息;文本附件提取正文注入;PDF 只落档;
  - 流式:send_stream 逐段产出增量,落库口径与 send 一致;生成器
    被关闭(前端取消)时不落库、不留半截消息;
  - 对话内 Skill 选择:选中 Skill 的 Content 作为附加 system
    提示注入本次发送(.NET 版经 BotSharp 按 skillId 注入,新系统
    无会话级 Skill 列,按「每条消息可选」口径实现,见 BATCH3_NOTES);
  - 图片生成:所选模型是文生图模型(is_image_model 按模型名
    判定)时,本条文本作 prompt 走 /images/generations,生成的
    图片作为助手消息的附件落档,前端内联展示;
  - 只读上下文注入:include_context 可带 account/positions,由
    宿主注入 context_provider 从 MT5 网关取实时数据拼成 system
    提示——这是 muse2api 不支持 tool_calls 时的降级替代:模型
    不能主动调工具,只能用随消息注入的只读快照;
  - MCP 实时数据注入:宿主可注入 mcp_context_provider
    (fn(content) -> 文本),发送前按本条消息内容识别品种/账户
    意图,从已配置的 MT5 MCP 实时拉取账户/持仓/行情/K 线拼成
    附加 system 提示。与 include_context 的区别:它不依赖调用
    方声明意图,且拉取失败不让整条发送失败——只注入失败注记,
    让模型如实告知用户(不要谎称没有配置 MCP)。

BotSharp 式工具调用仍不在范围(供应方 muse2api 不支持
tool_calls)。
"""

from __future__ import annotations

from ..infrastructure import llm_client
from ..infrastructure.persistence import ai_configs, ef
from . import attachments as attachments_svc
from .errors import ServiceError

SYSTEM_PROMPT = (
    "你是 OpenOrders 交易系统的 AI 助手,熟悉黄金(XAUUSD)与外汇交易、"
    "MT5、策略配置与风险管理。回答用中文,简洁务实;涉及交易建议时"
    "明确标注不确定性与风险,不承诺收益。")

_HISTORY_LIMIT = 40

# 图片生成模型判定:模型名含任一片段即走 /images/generations,
# 不走对话补全(这类模型多半也不接受 chat 形状的请求)。
_IMAGE_MODEL_MARKERS = ("image", "dall-e", "dalle", "flux", "imagen",
                        "seedream", "stable-diffusion", "gpt-image")

_IMAGE_EXTS = {"image/png": ".png", "image/jpeg": ".jpg",
               "image/gif": ".gif", "image/webp": ".webp"}


def is_image_model(model: str) -> bool:
    """按模型名判断是否为文生图模型(大小写不敏感,子串命中)。"""
    name = (model or "").lower()
    return any(marker in name for marker in _IMAGE_MODEL_MARKERS)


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
        # 只读上下文提供者(宿主注入):fn(kind) -> 提示文本,失败抛异常
        self.context_provider = None
        # MCP 实时数据提供者(宿主注入):fn(content) -> 提示文本,
        # 可抛异常;_prepare 捕获后转失败注记,不让发送失败
        self.mcp_context_provider = None
        # 默认供应方查询(宿主注入):fn() -> int|None,返回用户在
        # 「AI 配置」里指定的默认供应方 id;未指定时返回 None,
        # _resolve_provider 据此在显式指定之后、第一个启用之前取用
        self.default_provider_lookup = None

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
            attachments_svc.delete_for_conversation(conn, conversation_id)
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
            by_message = attachments_svc.list_for_messages(
                conn, [r["Id"] for r in rows])
            return [{"id": r["Id"], "conversation_id": conversation_id,
                     "role": r["Role"], "content": r["Content"],
                     "attachments": by_message.get(r["Id"], []),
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
        if provider is None and self.default_provider_lookup is not None:
            default_id = self.default_provider_lookup()
            if default_id:
                candidate = ai_configs.get_provider(conn, default_id)
                if candidate is not None and candidate["enabled"]:
                    provider = candidate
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

    def _prepare(self, conn, conversation_id: int, content: str,
                 provider_id=None, model: str = "", skill_id=None,
                 attachment_ids=None, include_context=None):
        """校验并组装一次发送所需的全部材料(不落库、不调上游)。"""
        content = (content or "").strip()
        staged = []
        for staged_id in (attachment_ids or []):
            meta = attachments_svc.load_staged(str(staged_id))
            if meta is None:
                raise ServiceError("附件已失效,请重新上传", 400)
            staged.append(meta)
        if len(staged) > attachments_svc.MAX_PER_MESSAGE:
            raise ServiceError(
                f"每条消息最多 {attachments_svc.MAX_PER_MESSAGE} 个附件",
                400)
        if not content and not staged:
            raise ServiceError("消息内容不能为空", 400)
        conversation = self._get_conversation(conn, conversation_id)
        if conversation is None:
            raise ServiceError("会话不存在", 404)
        provider = self._resolve_provider(conn, conversation,
                                          provider_id)
        use_model = model or provider.get("model") or ""
        # 多模态门控:带图片时,模型在可选列表里且未标记多模态 → 明确拦截
        if any(m["is_image"] for m in staged):
            detail = ai_configs.get_model_multimodal(
                conn, provider["id"], use_model)
            if detail is not None and not detail["multimodal"]:
                raise ServiceError(
                    f"当前模型「{use_model}」未标记为支持多模态(看图),"
                    "无法发送图片附件。请换一个多模态模型,或在"
                    "「AI 配置」里对该模型点「自动检测」确认,或手动"
                    "标记为多模态后再发。", 400)
        messages = [{"role": "system", "content": SYSTEM_PROMPT}]
        if skill_id:
            try:
                skill = ai_configs.get_skill(conn, int(skill_id))
            except (TypeError, ValueError):
                skill = None
            if skill is not None and skill["enabled"] \
                    and skill["content"]:
                messages.append({
                    "role": "system",
                    "content": f"以下是本次对话选用的 Skill"
                               f"「{skill['name']}」的要求,请遵循:\n"
                               f"{skill['content']}"})
        for kind in (include_context or []):
            if self.context_provider is None:
                break
            try:
                text = self.context_provider(str(kind))
            except Exception as e:
                raise ServiceError(f"读取实时上下文失败:{e}", 502)
            if text:
                messages.append({"role": "system", "content": text})
        if self.mcp_context_provider is not None:
            # MCP 拉取失败刻意不向上抛(与 context_provider 的口径
            # 不同):注入失败注记,让模型如实告知用户本次没拉到
            try:
                mcp_text = self.mcp_context_provider(content)
            except Exception as e:
                mcp_text = (
                    f"【MCP 实时数据拉取失败：{e}】"
                    "(MCP 已配置但本次拉取失败，请如实告知用户"
                    "失败原因，不要说没有配置 MCP。)")
            if mcp_text:
                messages.append({"role": "system",
                                 "content": mcp_text})
        history = conn.execute(
            "SELECT Role, Content FROM AiMessages"
            " WHERE AiConversationId=? ORDER BY Id DESC LIMIT ?",
            (conversation_id, _HISTORY_LIMIT)).fetchall()
        for row in reversed(history):
            messages.append({"role": row["Role"],
                             "content": row["Content"]})
        messages.append({"role": "user",
                         "content": self._user_content(content, staged)})
        return {"conversation": conversation, "provider": provider,
                "model": use_model, "messages": messages,
                "staged": staged, "content": content}

    @staticmethod
    def _user_content(content: str, staged: list[dict]):
        """组装发给上游的用户消息:无附件时纯文本;有附件时用
        OpenAI 兼容的多部分内容(文本 + image_url + 文本附件正文)。"""
        if not staged:
            return content
        parts = [{"type": "text",
                  "text": content or "请查看我上传的附件。"}]
        for meta in staged:
            if meta["is_image"]:
                parts.append({"type": "image_url", "image_url": {
                    "url": meta["data_url"]}})
            elif meta["kind"] == "text":
                parts.append({
                    "type": "text",
                    "text": f"\n【附件 {meta['file_name']} 正文】\n"
                            f"{meta['extracted_text']}"})
            else:  # PDF:OpenAI 兼容对话无通用文件部件,只落档并注明
                parts.append({
                    "type": "text",
                    "text": f"\n【附件 {meta['file_name']}(PDF,"
                            f"{meta['size']} 字节)已存档;当前通道无法"
                            f"直接解析 PDF 正文】"})
        return parts

    def _generate_image_reply(self, prepared: dict):
        """图片模型分支:本条文本作 prompt 调文生图,图片先暂存、
        落库时随助手消息认领。返回 (助手消息正文, 暂存附件列表)。"""
        prompt = prepared["content"]
        if not prompt:
            raise ServiceError("请先输入图片描述", 400)
        provider = prepared["provider"]
        try:
            raw, mime, revised = llm_client.generate_image(
                provider["base_url"], provider["api_key"],
                prepared["model"], prompt, timeout=180)
        except Exception as e:
            raise ServiceError(f"供应方调用失败:{e}", 502)
        try:
            descriptor = attachments_svc.stage(
                f"生成图片{_IMAGE_EXTS.get(mime, '.png')}", raw)
        except ServiceError as e:
            raise ServiceError(
                f"上游返回的内容不是可保存的图片:{e.message}", 502)
        meta = attachments_svc.load_staged(descriptor["staged_id"])
        if meta is None:
            raise ServiceError("生成图片暂存失败,请重试", 500)
        reply = "已按你的描述生成图片。"
        if revised and revised != prompt:
            reply += f"\n(上游修订后的提示词:{revised})"
        return reply, [meta]

    def _persist(self, conn, prepared: dict, reply: str,
                 assistant_staged=None) -> dict:
        conversation_id = prepared["conversation"]["id"]
        stamp = ef.utc_text()
        cur = conn.execute(
            "INSERT INTO AiMessages (AiConversationId, Role,"
            " Content, CreatedUtc) VALUES (?, 'user', ?, ?)",
            (conversation_id, prepared["content"], stamp))
        user_id = cur.lastrowid
        claimed = attachments_svc.claim(conn, user_id,
                                        prepared["staged"])
        user_message = {"id": user_id,
                        "conversation_id": conversation_id,
                        "role": "user", "content": prepared["content"],
                        "attachments": claimed, "created_at": stamp}
        cur = conn.execute(
            "INSERT INTO AiMessages (AiConversationId, Role,"
            " Content, CreatedUtc) VALUES (?, 'assistant', ?, ?)",
            (conversation_id, reply, stamp))
        assistant_id = cur.lastrowid
        assistant_claimed = attachments_svc.claim(
            conn, assistant_id, assistant_staged or [])
        assistant_message = {"id": assistant_id,
                             "conversation_id": conversation_id,
                             "role": "assistant", "content": reply,
                             "attachments": assistant_claimed,
                             "created_at": stamp}
        if prepared["conversation"]["title"] == "新对话":
            title = prepared["content"][:24] or "附件消息"
            conn.execute(
                "UPDATE AiConversations SET Title=? WHERE Id=?",
                (title, conversation_id))
        conn.commit()
        return {"user_message": user_message,
                "assistant_message": assistant_message,
                "provider": prepared["provider"]["name"],
                "model": prepared["model"]}

    def send(self, conversation_id: int, content: str,
             provider_id=None, model: str = "", skill_id=None,
             attachment_ids=None, include_context=None) -> dict:
        conn = self._connect()
        try:
            prepared = self._prepare(
                conn, conversation_id, content, provider_id, model,
                skill_id, attachment_ids, include_context)
            if is_image_model(prepared["model"]):
                reply, staged = self._generate_image_reply(prepared)
                return self._persist(conn, prepared, reply,
                                     assistant_staged=staged)
            try:
                reply = llm_client.chat_messages(
                    prepared["provider"]["base_url"],
                    prepared["provider"]["api_key"], prepared["model"],
                    prepared["messages"], timeout=120)
            except Exception as e:
                raise ServiceError(f"供应方调用失败:{e}", 502)
            return self._persist(conn, prepared, reply)
        finally:
            conn.close()

    def send_stream(self, conversation_id: int, content: str,
                    provider_id=None, model: str = "", skill_id=None,
                    attachment_ids=None, include_context=None):
        """流式发送:逐个 yield {"type":"delta","text":...},结束时
        yield {"type":"done", ...}(与 send 同形状的落库结果)。
        生成器被关闭(前端取消/断开)时不落库、直接结束。"""
        conn = self._connect()
        try:
            prepared = self._prepare(
                conn, conversation_id, content, provider_id, model,
                skill_id, attachment_ids, include_context)
            if is_image_model(prepared["model"]):
                # 图片生成没有流式增量:生成完直接产出 done
                reply, staged = self._generate_image_reply(prepared)
                result = self._persist(conn, prepared, reply,
                                       assistant_staged=staged)
                yield {"type": "done", **result}
                return
            chunks: list[str] = []
            staged_images: list[dict] = []
            stream = llm_client.chat_messages_stream(
                prepared["provider"]["base_url"],
                prepared["provider"]["api_key"], prepared["model"],
                prepared["messages"], timeout=120)
            try:
                for event in stream:
                    if event["type"] == "reasoning":
                        # 思考过程只透传展示,不落库、不计入正文
                        yield {"type": "reasoning", "text": event["text"]}
                    elif event["type"] == "image":
                        # 多模态模型在对话里直接返回的图片:暂存后
                        # 随助手消息落库展示(同图片生成分支口径);
                        # 单张存不下不影响正文回复
                        try:
                            descriptor = attachments_svc.stage(
                                f"生成图片{_IMAGE_EXTS.get(event['mime'], '.png')}",
                                event["data"])
                            meta = attachments_svc.load_staged(
                                descriptor["staged_id"])
                            if meta is not None:
                                staged_images.append(meta)
                        except ServiceError:
                            pass
                    else:
                        chunks.append(event["text"])
                        yield {"type": "delta", "text": event["text"]}
            except GeneratorExit:
                stream.close()
                raise
            except Exception as e:
                raise ServiceError(f"供应方调用失败:{e}", 502)
            result = self._persist(conn, prepared, "".join(chunks),
                                   assistant_staged=staged_images or None)
            yield {"type": "done", **result}
        finally:
            conn.close()
