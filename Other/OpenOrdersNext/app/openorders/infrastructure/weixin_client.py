# -*- coding: utf-8 -*-
"""
微信 iLink 协议客户端(基础设施层,对应 .NET 版 WeixinProtocolClient):
腾讯官方 ilinkai.weixin.qq.com 的 bot 协议(扫码登录 + getupdates
长轮询 + sendmessage),纯 HTTP JSON。

协议要点(与 .NET 版一致):
  - 请求头 iLink-App-Id: bot、iLink-App-ClientVersion: 132106;
    非扫码轮询请求另带 AuthorizationType: ilink_bot_token 与
    X-WECHAT-UIN(base64 的随机 uint32 十进制串);
  - base_info = {channel_version: "2.4.10", bot_agent: "OpenOrders/1.0.0"};
  - 接口根地址严格校验:必须是 *.weixin.qq.com 的 HTTPS 根地址;
  - 应答 ret/errcode 非 0 即失败;errcode -2 且细节像上下文失效时,
    发送可去掉 context_token 重试一次;
  - 超时:扫码轮询与 getupdates 40 秒,其余 20 秒。
"""

from __future__ import annotations

import base64
import json
import secrets
import urllib.error
import urllib.parse
import urllib.request

DEFAULT_BASE_URL = "https://ilinkai.weixin.qq.com/"
_PROTOCOL_VERSION = "2.4.10"
_BOT_AGENT = "OpenOrders/1.0.0"


class WeixinProtocolError(Exception):
    def __init__(self, code: int, detail: str = "",
                 retry_without_context: bool = False):
        super().__init__(f"微信协议错误 {code}:{detail}")
        self.code = code
        self.detail = detail
        self.retry_without_context = retry_without_context


def normalize_base_url(value: str) -> str:
    candidate = value if "://" in value else "https://" + value
    parsed = urllib.parse.urlparse(candidate)
    host = (parsed.hostname or "").lower()
    if parsed.scheme != "https" or (parsed.port or 443) != 443 \
            or not host.endswith(".weixin.qq.com") \
            or parsed.username or parsed.password \
            or parsed.query or parsed.fragment \
            or parsed.path not in ("", "/"):
        raise ValueError(
            "微信接口必须使用已验证的 weixin.qq.com 子域名 HTTPS 根地址。")
    return f"https://{host}/"


def read_string(obj: dict, name: str) -> str:
    if not isinstance(obj, dict):
        return ""
    value = obj.get(name)
    if isinstance(value, str):
        return value
    if isinstance(value, (int, float)):
        return str(value)
    return ""


def _base_info() -> dict:
    return {"channel_version": _PROTOCOL_VERSION,
            "bot_agent": _BOT_AGENT}


def _is_context_failure(detail: str) -> bool:
    lowered = detail.lower()
    return (not detail.strip()
            or "prepare failed" in lowered
            or "context token" in lowered
            or "context_token" in lowered
            or "expired" in lowered
            or "过期" in detail
            or "上下文" in detail)


class WeixinProtocolClient:
    def _request(self, base_url: str, path: str, body: dict | None,
                 token: str = "", status_poll: bool = False) -> dict:
        url = urllib.parse.urljoin(normalize_base_url(base_url), path)
        headers = {
            "iLink-App-Id": "bot",
            "iLink-App-ClientVersion": "132106",
            "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64)"
                          " OpenOrdersPy/1.0",
        }
        data = None
        if not status_poll:
            headers["AuthorizationType"] = "ilink_bot_token"
            random_uin = str(secrets.randbits(32))
            headers["X-WECHAT-UIN"] = base64.b64encode(
                random_uin.encode()).decode()
        if token:
            headers["Authorization"] = f"Bearer {token}"
        if body is not None:
            data = json.dumps(body).encode("utf-8")
            headers["Content-Type"] = "application/json"
        request = urllib.request.Request(
            url, data=data, headers=headers,
            method="POST" if body is not None else "GET")
        timeout = 40 if (status_poll or path.endswith("getupdates")) else 20
        try:
            with urllib.request.urlopen(request, timeout=timeout) as resp:
                raw = resp.read()
        except urllib.error.HTTPError as e:
            raise WeixinProtocolError(e.code)
        if len(raw) > 4 * 1024 * 1024:
            raise WeixinProtocolError(-1, "应答过大")
        payload = json.loads(raw.decode("utf-8"))
        if not isinstance(payload, dict):
            raise WeixinProtocolError(-1, "微信接口返回的 JSON 不是对象。")
        for name in ("ret", "errcode"):
            code = payload.get(name)
            if isinstance(code, (int, float)) and int(code) != 0:
                detail = read_string(payload, "errmsg").strip()
                raise WeixinProtocolError(
                    int(code), detail,
                    retry_without_context=(
                        int(code) == -2 and _is_context_failure(detail)))
        return payload

    def create_qr(self) -> dict:
        return self._request(
            DEFAULT_BASE_URL, "ilink/bot/get_bot_qrcode?bot_type=3",
            {"local_token_list": []})

    def poll_qr(self, base_url: str, qr_code: str,
                verify_code: str = "") -> dict:
        path = "ilink/bot/get_qrcode_status?qrcode=" + \
            urllib.parse.quote(qr_code, safe="")
        if verify_code:
            path += "&verify_code=" + urllib.parse.quote(
                verify_code, safe="")
        return self._request(base_url, path, None, status_poll=True)

    def get_updates(self, base_url: str, token: str,
                    cursor: str) -> dict:
        return self._request(
            base_url, "ilink/bot/getupdates",
            {"get_updates_buf": cursor, "base_info": _base_info()},
            token=token)

    def send_text(self, base_url: str, token: str, peer_id: str,
                  context_token: str, client_id: str, text: str) -> dict:
        try:
            return self._request(
                base_url, "ilink/bot/sendmessage",
                self._text_body(peer_id, client_id, text, context_token),
                token=token)
        except WeixinProtocolError as e:
            if e.retry_without_context and context_token:
                return self._request(
                    base_url, "ilink/bot/sendmessage",
                    self._text_body(peer_id, client_id, text, ""),
                    token=token)
            raise

    @staticmethod
    def _text_body(peer_id: str, client_id: str, text: str,
                   context_token: str) -> dict:
        message = {
            "from_user_id": "",
            "to_user_id": peer_id,
            "client_id": client_id,
            "message_type": 2,
            "message_state": 2,
            "item_list": [{"type": 1, "text_item": {"text": text}}],
        }
        if context_token:
            message["context_token"] = context_token
        return {"msg": message, "base_info": _base_info()}


def extract_text(message: dict) -> str:
    """从入站消息的 item_list 中提取文本(type=1);无文本返回空串。"""
    items = message.get("item_list")
    if not isinstance(items, list):
        return ""
    parts = []
    for item in items:
        if isinstance(item, dict) and item.get("type") == 1:
            text_item = item.get("text_item") or {}
            text = text_item.get("text")
            if isinstance(text, str):
                parts.append(text)
    return "\n".join(parts)
