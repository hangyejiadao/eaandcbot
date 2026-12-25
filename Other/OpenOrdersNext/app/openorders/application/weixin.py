# -*- coding: utf-8 -*-
"""
微信子系统(应用服务,对应 .NET 版 WeixinAccountService /
WeixinReceiver / WeixinMessageService / WeixinOutboundQueue /
WeixinDirectDeliveryService 的核心口径),直连旧库 Weixin 系列表:

  - 一个网站用户绑定一个 iLink 机器人(扫码登录);bot_token 与
    会话 context_token 在旧库里是 .NET 侧 DataProtection 密文列:
    新系统扫码得到的令牌仍存边车库、密文列原样不动;读取时边车
    优先,边车没有则经 ef.decrypt_protected 按 .NET 密钥环解密
    密文列沿用,解不了才视作没有(.NET 绑定的账号一般不必再扫码);
  - 接收循环对启用的账号做 getupdates 长轮询:游标持久化、按
    remote_message_id 去重(WeixinInboxMessages 只做去重台账,
    与 .NET 一样不落消息正文)、只处理白名单用户(扫码人)的消息;
  - 入站文本映射到一个 AI 会话(按联系人复用),经账号绑定的
    供应方/模型生成回复,回复进出站队列(边车库)发送;
  - 直接发送(系统通知/定时任务投递)立即发送并落出站记录;
  - 非文本消息(图片/文件等媒体)只登记不处理,媒体服务未移植。
"""

from __future__ import annotations

import json
import threading
import time
import uuid

from ..infrastructure.persistence import ai_configs, ef, sidecar
from ..infrastructure.persistence.db import now_str
from ..infrastructure.weixin_client import (
    WeixinProtocolClient,
    WeixinProtocolError,
    extract_text,
    normalize_base_url,
    read_string,
)
from .errors import ServiceError

_LOGIN_TTL_SECONDS = 300


# .NET 版微信令牌的 DataProtection 用途链(应用名 + CreateProtector 实参)
_WEIXIN_TOKEN_PURPOSES = ("OpenOrders", "OpenOrders.WeixinTokens.v1")
_WEIXIN_CTX_PURPOSES = ("OpenOrders",
                        "OpenOrders.WeixinContextTokens.v1")


def _token_key(owner: str) -> str:
    return f"weixin_token:{owner}"


def _ctx_key(owner: str) -> str:
    return f"weixin_ctx:{owner}"


def _qr_png_data_url(content: str) -> str:
    """把微信返回的二维码内容在服务端生成 PNG 图片 data URL。

    同老系统口径:qrcode_img_content 是待编码的文本(扫码后打开的
    链接),不是图片地址,直接当 <img src> 会裂图;老 .NET 侧用
    PngByteQRCodeHelper 按 ECC M、模块 6px 生成 PNG 再以 base64
    data URL 下发,这里用 segno 等价实现。"""
    import base64
    import io

    import segno

    buffer = io.BytesIO()
    segno.make(content, error="m").save(buffer, kind="png", scale=6)
    return ("data:image/png;base64,"
            + base64.b64encode(buffer.getvalue()).decode("ascii"))


class WeixinService:
    def __init__(self, connect, assistant, log, client=None):
        self._connect = connect
        self._assistant = assistant
        self._log = log
        self._client = client or WeixinProtocolClient()
        self._logins: dict[str, dict] = {}
        self._lock = threading.Lock()

    # ---------- 账号 ----------

    def _account_row(self, conn, owner: str):
        return conn.execute(
            "SELECT * FROM WeixinAccounts WHERE UserName=?",
            (owner,)).fetchone()

    def _account_dict(self, row, with_token: bool = False) -> dict:
        owner = row["UserName"]
        token = sidecar.get_setting(_token_key(owner))
        if not token and row["ProtectedToken"]:
            # 边车没有令牌时,回退解密旧库里 .NET 存的密文令牌
            token = ef.decrypt_protected(
                row["ProtectedToken"], _WEIXIN_TOKEN_PURPOSES) or ""
        result = {
            "username": owner, "bot_id": row["BotId"],
            "allowed_user_id": row["AllowedUserId"],
            "base_url": row["BaseUrl"], "cursor": row["Cursor"],
            "provider_id": row["ProviderId"], "model": row["Model"],
            "skill_id": row["SkillId"],
            "enabled": bool(row["Enabled"]), "status": row["Status"],
            "last_error": row["LastError"] or "",
            "last_poll_at": ef.utc_text(
                ef.parse_dt(row["LastPollUtc"]) or ef.utc_now())
            if row["LastPollUtc"] else "",
            "has_token": bool(token),
            "token_in_dotnet": bool(row["ProtectedToken"]) and not token,
        }
        if with_token:
            result["token"] = token
        return result

    def get_account(self, owner: str) -> dict | None:
        conn = self._connect()
        try:
            row = self._account_row(conn, owner)
            return self._account_dict(row) if row else None
        finally:
            conn.close()

    def update_settings(self, owner: str, provider_id: int, model: str,
                        enabled: bool, skill_id=None) -> dict:
        conn = self._connect()
        try:
            row = self._account_row(conn, owner)
            if row is None:
                raise ServiceError("尚未绑定微信机器人", 404)
            # Skill 校验同 .NET:必须是存在且已启用的 Skill
            if skill_id:
                skill = ai_configs.get_skill(conn, int(skill_id))
                if skill is None or not skill["enabled"]:
                    raise ServiceError("所选 Skill 不存在或未启用", 400)
            status = row["Status"]
            if status != "expired":
                status = "connected" if enabled else "paused"
            conn.execute(
                "UPDATE WeixinAccounts SET ProviderId=?, Model=?,"
                " SkillId=?, Enabled=?, Status=? WHERE UserName=?",
                (provider_id, model, int(skill_id) if skill_id else None,
                 1 if enabled else 0, status, owner))
            conn.commit()
        finally:
            conn.close()
        return self.get_account(owner)

    def unbind(self, owner: str) -> None:
        conn = self._connect()
        try:
            conn.execute(
                "DELETE FROM WeixinAccounts WHERE UserName=?", (owner,))
            conn.execute(
                "DELETE FROM WeixinConversations WHERE UserName=?",
                (owner,))
            conn.commit()
        finally:
            conn.close()
        sidecar.set_setting(_token_key(owner), "")
        sidecar.set_setting(_ctx_key(owner), "")

    # ---------- 扫码登录 ----------

    def start_login(self, owner: str, provider_id: int, model: str,
                    enabled: bool, skill_id=None) -> dict:
        response = self._client.create_qr()
        qr_code = read_string(response, "qrcode")
        content = read_string(response, "qrcode_img_content")
        if not qr_code or len(qr_code) > 4096 or not content \
                or len(content.encode("utf-8")) > 2000:
            raise ServiceError("微信服务未返回有效二维码,请稍后重试", 502)
        image = _qr_png_data_url(content)
        session_id = uuid.uuid4().hex
        with self._lock:
            self._logins[owner] = {
                "id": session_id, "qrcode": qr_code,
                "base_url": "https://ilinkai.weixin.qq.com/",
                "status": "wait", "provider_id": provider_id,
                "model": model, "enabled": enabled,
                "skill_id": int(skill_id) if skill_id else None,
                "expires_at": time.time() + _LOGIN_TTL_SECONDS,
            }
        return {"session_id": session_id, "status": "wait",
                "image": image,
                "expires_at": time.strftime(
                    "%Y-%m-%d %H:%M:%S",
                    time.localtime(time.time() + _LOGIN_TTL_SECONDS))}

    def poll_login(self, owner: str, session_id: str,
                   verify_code: str = "") -> dict:
        with self._lock:
            login = self._logins.get(owner)
        if login is None or login["id"] != session_id:
            raise ServiceError("二维码已被替换或取消,请使用当前二维码。", 400)
        if time.time() > login["expires_at"]:
            with self._lock:
                self._logins.pop(owner, None)
            return {"session_id": session_id, "status": "expired",
                    "image": "", "message": "二维码已过期,请重新获取。"}
        try:
            response = self._client.poll_qr(
                login["base_url"], login["qrcode"], verify_code)
        except WeixinProtocolError as e:
            raise ServiceError(f"微信扫码状态查询失败:{e}", 502)
        status = read_string(response, "status")
        login["status"] = status
        if status == "scaned_but_redirect":
            login["base_url"] = normalize_base_url(
                read_string(response, "redirect_host"))
        if status == "confirmed":
            self._bind(owner, login, response)
        if status in ("confirmed", "expired", "verify_code_blocked",
                      "binded_redirect"):
            with self._lock:
                self._logins.pop(owner, None)
        message = {
            "wait": "等待扫码",
            "scaned": "已扫码,请在微信上确认",
            "scaned_but_redirect": "已扫码,正在切换服务节点",
            "confirmed": "绑定成功",
            "expired": "二维码已过期,请重新获取。",
            "verify_code_blocked": "验证码错误次数过多,请重新获取二维码。",
            "binded_redirect": "该机器人已绑定,正在跳转",
        }.get(status, status)
        return {"session_id": session_id, "status": status,
                "image": "", "message": message}

    def _bind(self, owner: str, login: dict, response: dict) -> None:
        token = read_string(response, "bot_token")
        bot_id = read_string(response, "ilink_bot_id")
        user_id = read_string(response, "ilink_user_id")
        base_url = read_string(response, "baseurl")
        if not token or len(token) > 8192 \
                or any(ord(c) < 32 for c in token) \
                or not bot_id or len(bot_id) > 256 \
                or not user_id or len(user_id) > 256:
            raise ServiceError(
                "微信确认结果缺少完整凭证或扫码人标识,尚未绑定,请重新扫码。",
                502)
        conn = self._connect()
        try:
            other = conn.execute(
                "SELECT UserName FROM WeixinAccounts WHERE BotId=?"
                " AND UserName<>?", (bot_id, owner)).fetchone()
            if other:
                raise ServiceError(
                    "这个微信机器人已经绑定其他网站用户,请先解除原绑定。",
                    400)
            enabled = 1 if login["enabled"] else 0
            status = "connected" if enabled else "paused"
            url = normalize_base_url(base_url or login["base_url"])
            existing = self._account_row(conn, owner)
            if existing is None:
                conn.execute(
                    "INSERT INTO WeixinAccounts (UserName, BotId,"
                    " AllowedUserId, ProtectedToken, BaseUrl, Cursor,"
                    " ProviderId, Model, SkillId, Enabled, Generation,"
                    " Status, LastError, LastPollUtc) VALUES (?, ?, ?,"
                    " '', ?, '', ?, ?, ?, ?, ?, ?, NULL, NULL)",
                    (owner, bot_id, user_id, url,
                     login["provider_id"], login["model"],
                     login.get("skill_id"), enabled,
                     str(uuid.uuid4()), status))
            else:
                conn.execute(
                    "UPDATE WeixinAccounts SET BotId=?,"
                    " AllowedUserId=?, BaseUrl=?, Cursor='',"
                    " ProviderId=?, Model=?, SkillId=?, Enabled=?,"
                    " Generation=?, Status=?, LastError=NULL"
                    " WHERE UserName=?",
                    (bot_id, user_id, url, login["provider_id"],
                     login["model"], login.get("skill_id"), enabled,
                     str(uuid.uuid4()), status, owner))
            conn.commit()
        finally:
            conn.close()
        # 令牌是 .NET 密文列写不进,存边车库供本系统使用
        sidecar.set_setting(_token_key(owner), token)
        sidecar.set_setting(_ctx_key(owner), "")

    # ---------- 发送 ----------

    def _context_token(self, owner: str, peer_id: str) -> str:
        try:
            mapping = json.loads(
                sidecar.get_setting(_ctx_key(owner)) or "{}")
        except ValueError:
            mapping = {}
        token = mapping.get(peer_id, "") if isinstance(mapping, dict) \
            else ""
        if token:
            return token
        return self._context_token_from_db(owner, peer_id)

    def _context_token_from_db(self, owner: str, peer_id: str) -> str:
        """边车没有时,回退解密旧库 WeixinConversations 的密文列。"""
        try:
            conn = self._connect()
            try:
                row = conn.execute(
                    "SELECT ProtectedContextToken FROM"
                    " WeixinConversations WHERE UserName=? AND PeerId=?"
                    " ORDER BY ContextUpdatedUtc DESC LIMIT 1",
                    (owner, peer_id)).fetchone()
            finally:
                conn.close()
        except Exception:
            return ""
        if row is None:
            return ""
        return ef.decrypt_protected(
            row["ProtectedContextToken"], _WEIXIN_CTX_PURPOSES) or ""

    def _save_context_token(self, owner: str, peer_id: str,
                            context: str) -> None:
        try:
            mapping = json.loads(
                sidecar.get_setting(_ctx_key(owner)) or "{}")
            if not isinstance(mapping, dict):
                mapping = {}
        except ValueError:
            mapping = {}
        mapping[peer_id] = context
        sidecar.set_setting(_ctx_key(owner), json.dumps(
            mapping, ensure_ascii=False))

    def _record_outbound(self, owner: str, peer_id: str, text: str,
                         status: str, error: str = "",
                         attempts: int = 1) -> None:
        conn = sidecar.connect()
        try:
            conn.execute(
                "INSERT INTO weixin_outbound (username, peer_id, text,"
                " status, attempts, error, created_at, sent_at)"
                " VALUES (?, ?, ?, ?, ?, ?, ?, ?)",
                (owner, peer_id, text, status, attempts, error,
                 now_str(), now_str() if status == "sent" else ""))
            conn.commit()
        finally:
            conn.close()

    def send_direct(self, owner: str, peer_id: str,
                    text: str) -> tuple[bool, str]:
        """立即发送一条文本(系统通知/页面测试);返回 (成功, 说明)。"""
        conn = self._connect()
        try:
            row = self._account_row(conn, owner)
            if row is None:
                return False, "该用户尚未绑定微信机器人"
            account = self._account_dict(row, with_token=True)
        finally:
            conn.close()
        if not account["token"]:
            return False, "令牌由 .NET 加密保存,新系统需重新扫码绑定"
        context = self._context_token(owner, peer_id)
        try:
            self._client.send_text(account["base_url"], account["token"],
                                   peer_id, context, uuid.uuid4().hex,
                                   text)
            self._record_outbound(owner, peer_id, text, "sent")
            return True, ""
        except Exception as e:
            self._record_outbound(owner, peer_id, text, "failed", str(e))
            return False, str(e)

    def send_for_task(self, bot_id: str, peer_id: str,
                      text: str) -> tuple[bool, str]:
        """定时任务按机器人编号投递:先按 bot_id 找账号,空则用第一个
        已绑定的账号(单用户场景的兜底);未指定 peer_id 时回退到
        该账号绑定的白名单联系人(AllowedUserId)。"""
        conn = self._connect()
        try:
            row = None
            if bot_id:
                row = conn.execute(
                    "SELECT UserName, AllowedUserId FROM WeixinAccounts"
                    " WHERE BotId=?",
                    (bot_id,)).fetchone()
            if row is None:
                row = conn.execute(
                    "SELECT UserName, AllowedUserId FROM WeixinAccounts"
                    " ORDER BY UserName LIMIT 1").fetchone()
            owner = row["UserName"] if row else ""
            target_peer = (peer_id or "").strip() or (
                (row["AllowedUserId"] or "").strip() if row else "")
        finally:
            conn.close()
        if not owner:
            return False, "尚未绑定任何微信机器人"
        if not target_peer:
            return False, "微信投递缺少目标联系人"
        return self.send_direct(owner, target_peer, text)

    def list_peers(self, owner: str) -> list[dict]:
        conn = self._connect()
        try:
            account = self._account_row(conn, owner)
            rows = conn.execute(
                "SELECT PeerId, ContextUpdatedUtc"
                " FROM WeixinConversations WHERE UserName=?",
                (owner,)).fetchall()
            peers = [{"peer_id": r["PeerId"],
                      "context_updated_at": ef.utc_text(
                          ef.parse_dt(r["ContextUpdatedUtc"])
                          or ef.utc_now())
                      if r["ContextUpdatedUtc"] else ""}
                     for r in rows]
            if account and account["AllowedUserId"] and all(
                    p["peer_id"] != account["AllowedUserId"]
                    for p in peers):
                peers.insert(0, {
                    "peer_id": account["AllowedUserId"],
                    "context_updated_at": "",
                    "note": "白名单用户(扫码人)"})
            return peers
        finally:
            conn.close()

    def list_messages(self, owner: str, limit: int = 50) -> dict:
        conn = self._connect()
        try:
            inbox = conn.execute(
                "SELECT * FROM WeixinInboxMessages WHERE UserName=?"
                " ORDER BY CreatedUtc DESC LIMIT ?",
                (owner, limit)).fetchall()
            result_inbox = [{
                "id": r["Id"], "bot_id": r["BotId"],
                "remote_message_id": r["RemoteMessageId"],
                "status": r["Status"], "error": r["Error"] or "",
                "created_at": ef.utc_text(
                    ef.parse_dt(r["CreatedUtc"]) or ef.utc_now()),
            } for r in inbox]
        finally:
            conn.close()
        conn = sidecar.connect()
        try:
            outbound = conn.execute(
                "SELECT * FROM weixin_outbound WHERE username=?"
                " ORDER BY id DESC LIMIT ?", (owner, limit)).fetchall()
            return {"inbox": result_inbox,
                    "outbound": [dict(r) for r in outbound]}
        finally:
            conn.close()

    # ---------- 接收循环 ----------

    def run_receiver_loop(self) -> None:
        while True:
            try:
                self._poll_all_once()
                self._flush_outbound()
            except Exception as e:
                self._log(f"微信接收循环异常:{e}", "warn")
            time.sleep(2)

    def _poll_all_once(self) -> None:
        conn = self._connect()
        try:
            rows = conn.execute(
                "SELECT * FROM WeixinAccounts WHERE Enabled=1"
                " AND Status='connected'").fetchall()
            accounts = [self._account_dict(r, with_token=True)
                        for r in rows]
        finally:
            conn.close()
        for account in accounts:
            if not account["token"]:
                continue  # 令牌在 .NET 密文里,新系统读不到,等重扫
            try:
                batch = self._client.get_updates(
                    account["base_url"], account["token"],
                    account["cursor"])
            except Exception as e:
                self._mark_poll_error(account, e)
                continue
            cursor = read_string(batch, "get_updates_buf")
            conn = self._connect()
            try:
                conn.execute(
                    "UPDATE WeixinAccounts SET Cursor=?, LastPollUtc=?,"
                    " LastError=NULL WHERE UserName=?",
                    (cursor or account["cursor"], ef.utc_text(),
                     account["username"]))
                conn.commit()
            finally:
                conn.close()
            for message in batch.get("msgs") or []:
                if isinstance(message, dict):
                    self._handle_message(account, message)

    def _mark_poll_error(self, account, error) -> None:
        detail = str(error)
        status = "connected"
        lowered = detail.lower()
        if "401" in detail or "token" in lowered or "登录" in detail \
                or "失效" in detail:
            status = "expired"
        conn = self._connect()
        try:
            conn.execute(
                "UPDATE WeixinAccounts SET Status=?, LastError=?,"
                " LastPollUtc=? WHERE UserName=?",
                (status, detail[:500], ef.utc_text(),
                 account["username"]))
            conn.commit()
        finally:
            conn.close()
        if status == "expired":
            self._log(
                f"微信机器人 {account['bot_id']} 登录态失效,需要重新扫码绑定",
                "warn")

    def _handle_message(self, account, message: dict) -> None:
        owner = account["username"]
        peer = read_string(message, "from_user_id")
        remote_id = (read_string(message, "message_id")
                     or read_string(message, "msg_id")
                     or uuid.uuid4().hex)
        text = extract_text(message)
        inbox_id = str(uuid.uuid4())
        conn = self._connect()
        try:
            seen = conn.execute(
                "SELECT Id FROM WeixinInboxMessages WHERE BotId=?"
                " AND RemoteMessageId=?",
                (account["bot_id"], remote_id)).fetchone()
            if seen is not None:
                return  # 重复消息直接跳过
            conn.execute(
                "INSERT INTO WeixinInboxMessages (Id, UserName, BotId,"
                " RemoteMessageId, Status, Error, CreatedUtc) VALUES"
                " (?, ?, ?, ?, 'processing', NULL, ?)",
                (inbox_id, owner, account["bot_id"], remote_id,
                 ef.utc_text()))
            conn.commit()
        finally:
            conn.close()

        def finish(status: str, error: str = "") -> None:
            c = self._connect()
            try:
                c.execute(
                    "UPDATE WeixinInboxMessages SET Status=?, Error=?"
                    " WHERE Id=?", (status, error[:500] or None,
                                    inbox_id))
                c.commit()
            finally:
                c.close()

        if peer != account["allowed_user_id"]:
            finish("ignored", "非白名单用户,已忽略")
            return
        if not text:
            finish("ignored", "非文本消息(媒体处理未移植)")
            return
        try:
            reply = self._reply_via_assistant(account, peer, message, text)
            self._enqueue_outbound(account, peer, reply)
            finish("replied")
        except Exception as e:
            finish("error", str(e))

    def _reply_via_assistant(self, account, peer: str, message: dict,
                             text: str) -> str:
        owner = account["username"]
        context = read_string(message, "context_token")
        if context:
            self._save_context_token(owner, peer, context)
        # /new 指令(同 .NET WeixinMessageService):重置该联系人的
        # 会话映射,开一个新会话并直接回复确认,不调用 AI
        reset = text.strip().lower() == "/new"
        conn = self._connect()
        try:
            row = conn.execute(
                "SELECT * FROM WeixinConversations WHERE UserName=?"
                " AND PeerId=?", (owner, peer)).fetchone()
            conversation_id = row["ConversationId"] if row else 0
            if conversation_id and not reset:
                alive = conn.execute(
                    "SELECT Id FROM AiConversations WHERE Id=?",
                    (conversation_id,)).fetchone()
                if alive is None:
                    conversation_id = 0
            if not conversation_id or reset:
                created = self._assistant.create_conversation(
                    f"微信 · {peer[:12]}", account["provider_id"],
                    account["model"])
                conversation_id = created["id"]
            if row is None:
                conn.execute(
                    "INSERT INTO WeixinConversations (Id, UserName,"
                    " BotId, PeerId, ConversationId,"
                    " ProtectedContextToken, ContextUpdatedUtc)"
                    " VALUES (?, ?, ?, ?, ?, '', ?)",
                    (str(uuid.uuid4()), owner, account["bot_id"], peer,
                     conversation_id, ef.utc_text()))
            else:
                conn.execute(
                    "UPDATE WeixinConversations SET ConversationId=?,"
                    " ContextUpdatedUtc=? WHERE Id=?",
                    (conversation_id, ef.utc_text(), row["Id"]))
            conn.commit()
        finally:
            conn.close()
        if reset:
            return "已开始新的微信 AI 对话。"
        try:
            result = self._assistant.send(
                conversation_id, text,
                account["provider_id"] or None, account["model"] or "",
                skill_id=account.get("skill_id"))
        except TypeError:
            # 兼容只接受 (会话, 文本) 的简化助手实现(测试替身)
            result = self._assistant.send(conversation_id, text)
        if "reply" in result:  # 兼容测试替身的简化返回
            return result["reply"]
        return result["assistant_message"]["content"]

    def _enqueue_outbound(self, account, peer: str, text: str) -> None:
        conn = sidecar.connect()
        try:
            conn.execute(
                "INSERT INTO weixin_outbound (username, peer_id, text,"
                " status, attempts, created_at) VALUES (?, ?, ?,"
                " 'pending', 0, ?)",
                (account["username"], peer, text, now_str()))
            conn.commit()
        finally:
            conn.close()

    def _flush_outbound(self) -> None:
        conn = sidecar.connect()
        try:
            rows = conn.execute(
                "SELECT * FROM weixin_outbound"
                " WHERE status='pending' AND attempts<3 ORDER BY id"
                " LIMIT 10").fetchall()
            rows = [dict(r) for r in rows]
        finally:
            conn.close()
        for row in rows:
            conn = self._connect()
            try:
                account_row = self._account_row(conn, row["username"])
                account = (self._account_dict(account_row,
                                              with_token=True)
                           if account_row else None)
            finally:
                conn.close()
            if account is None or not account["token"]:
                self._set_outbound(row["id"], "failed",
                                   row["attempts"] + 1,
                                   "账号已解绑或令牌不可用")
                continue
            context = self._context_token(row["username"],
                                          row["peer_id"])
            try:
                self._client.send_text(
                    account["base_url"], account["token"],
                    row["peer_id"], context, uuid.uuid4().hex,
                    row["text"])
                self._set_outbound(row["id"], "sent",
                                   row["attempts"] + 1, "")
            except Exception as e:
                attempts = row["attempts"] + 1
                self._set_outbound(
                    row["id"],
                    "failed" if attempts >= 3 else "pending",
                    attempts, str(e))

    def _set_outbound(self, row_id: int, status: str, attempts: int,
                      error: str) -> None:
        conn = sidecar.connect()
        try:
            conn.execute(
                "UPDATE weixin_outbound SET status=?, attempts=?,"
                " error=?, sent_at=? WHERE id=?",
                (status, attempts, error[:500],
                 now_str() if status == "sent" else "", row_id))
            conn.commit()
        finally:
            conn.close()
