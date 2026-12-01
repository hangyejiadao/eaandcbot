# -*- coding: utf-8 -*-
"""
大模型客户端 —— OpenAI 兼容 /chat/completions(标准库 urllib 实现)。
供应方在 ai_providers 表里配置(base_url / api_key / model),
可接 muse2api 网关、OpenAI、DeepSeek 等任意兼容端点。
注意:走 muse2api 时它不支持 tool_calls,这里只用普通对话补全,不受影响。
"""

from __future__ import annotations

import base64
import json
import urllib.request

# 必须带普通浏览器 UA:Cloudflare 会直接 403 掉 Python-urllib 的
# 默认 UA(实测 aiapi.hangyejiadao.vip 同请求 Python UA 吃 403、
# 浏览器 UA 正常),博客 MCP 与日志 MCP 客户端踩过同一个坑。
_USER_AGENT = ("Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
              "AppleWebKit/537.36 (KHTML, like Gecko) "
              "Chrome/131.0.0.0 Safari/537.36")

SIGNAL_SYSTEM_PROMPT = """你是一名严谨的黄金交易信号分析师。你会收到多因子面板和最近K线摘要。
你必须只输出一个 JSON 对象,不要任何额外文字,结构:
{"direction": "long" | "short" | "none",
 "confidence": 0到1的小数,
 "regime": "uptrend" | "downtrend" | "range" | "crisis",
 "entry": 数字, "stop_loss": 数字, "take_profit": 数字,
 "quality": 1到5的整数(形态质量),
 "reason": "不超过80字的中文理由"}
规则:
- 没有足够把握时 direction 输出 "none",不要硬凑信号。
- entry 用当前价附近可成交的价格;stop_loss/take_profit 给绝对价格。
- 盈亏比(take_profit 与 entry 的距离 / stop_loss 与 entry 的距离)不得低于 1.5,否则 direction 输出 "none"。
- RSI 只作背景参考,不要单独用它定方向;动量因子(ROC)与趋势背景冲突时降低 confidence。"""


def list_models(base_url: str, api_key: str,
                timeout: float = 20.0) -> list[str]:
    """拉供应方的模型列表:GET {base_url}/models(OpenAI 兼容)。"""
    url = base_url.rstrip("/") + "/models"
    headers = {"User-Agent": _USER_AGENT}
    if api_key:
        headers["Authorization"] = f"Bearer {api_key}"
    req = urllib.request.Request(url, headers=headers, method="GET")
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        data = json.loads(resp.read().decode("utf-8"))
    ids = []
    for item in data.get("data", []):
        mid = item.get("id") if isinstance(item, dict) else None
        if mid and mid not in ids:
            ids.append(mid)
    return sorted(ids)


def chat_messages(base_url: str, api_key: str, model: str,
                  messages: list[dict], timeout: float = 120.0,
                  temperature: float = 0.2) -> str:
    """多轮对话补全:messages 为 [{role, content}, ...],返回回复文本。"""
    url = base_url.rstrip("/") + "/chat/completions"
    body = {
        "model": model,
        "messages": messages,
        "temperature": temperature,
    }
    req = urllib.request.Request(
        url,
        data=json.dumps(body).encode("utf-8"),
        headers={
            "Content-Type": "application/json",
            "Authorization": f"Bearer {api_key}",
            "User-Agent": _USER_AGENT,
        },
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        data = json.loads(resp.read().decode("utf-8"))
    return data["choices"][0]["message"]["content"]


def _reasoning_text(value):
    """思考过程字段归一:字符串直接用;个别网关给的是
    {"text": ...} / {"content": ...} 对象,取其中的文本。"""
    if isinstance(value, str):
        return value
    if isinstance(value, dict):
        return value.get("text") or value.get("content") or ""
    return ""


def _image_event(entry):
    """把聊天响应里的一条图片条目解析成图片事件
    {"type": "image", "data": bytes, "mime": ...};认不出或
    下载失败返回 None(不影响正文)。常见形状:
    {"image_url": {"url": ...}} / {"url": ...} / {"b64_json": ...},
    url 可以是 data: URL 或 http(s) 地址(带 UA 下载)。"""
    if not isinstance(entry, dict):
        return None
    url = ""
    image_url = entry.get("image_url")
    if isinstance(image_url, dict):
        url = image_url.get("url") or ""
    elif isinstance(image_url, str):
        url = image_url
    if not url:
        url = entry.get("url") or ""
    data = None
    if entry.get("b64_json"):
        try:
            data = base64.b64decode(entry["b64_json"])
        except Exception:
            return None
    elif url.startswith("data:"):
        try:
            data = base64.b64decode(url.split(",", 1)[1])
        except Exception:
            return None
    elif url.startswith(("http://", "https://")):
        try:
            req = urllib.request.Request(
                url, headers={"User-Agent": _USER_AGENT})
            with urllib.request.urlopen(req, timeout=60) as resp:
                data = resp.read()
        except Exception:
            return None
    if not data:
        return None
    mime = _sniff_image_mime(data)
    if not mime:
        return None
    return {"type": "image", "data": data, "mime": mime}


def chat_messages_stream(base_url: str, api_key: str, model: str,
                         messages: list[dict], timeout: float = 120.0,
                         temperature: float = 0.2):
    """流式对话补全:逐段 yield {"type": "content"|"reasoning",
    "text": ...} 或 {"type": "image", "data": bytes, "mime": ...}
    (OpenAI 兼容 SSE;reasoning 为模型思考过程增量,网关透传
    reasoning_content / reasoning / thinking 字段时才有;image 为
    多模态模型在对话回复里直接返回的图片)。

    上游忽略 stream 参数、直接返回整段 JSON 时也能兼容(整段作为
    一次增量产出)。生成器被提前关闭(前端取消)时关闭上游连接,
    不再继续读取。
    """
    url = base_url.rstrip("/") + "/chat/completions"
    body = {
        "model": model,
        "messages": messages,
        "temperature": temperature,
        "stream": True,
    }
    req = urllib.request.Request(
        url,
        data=json.dumps(body).encode("utf-8"),
        headers={
            "Content-Type": "application/json",
            "Authorization": f"Bearer {api_key}",
            "Accept": "text/event-stream",
            "User-Agent": _USER_AGENT,
        },
        method="POST",
    )
    resp = urllib.request.urlopen(req, timeout=timeout)
    try:
        content_type = resp.headers.get_content_type()
        if content_type != "text/event-stream":
            data = json.loads(resp.read().decode("utf-8"))
            message = data["choices"][0].get("message") or {}
            reasoning = _reasoning_text(
                message.get("reasoning_content")
                or message.get("reasoning")
                or message.get("thinking"))
            if reasoning:
                yield {"type": "reasoning", "text": reasoning}
            content = message.get("content")
            if isinstance(content, list):
                # 多部分内容:文本部分拼正文,图片部分单独成图
                texts = []
                for part in content:
                    if not isinstance(part, dict):
                        continue
                    if part.get("type") == "text":
                        texts.append(part.get("text") or "")
                    else:
                        event = _image_event(part)
                        if event:
                            yield event
                content = "".join(texts)
            for entry in message.get("images") or []:
                event = _image_event(entry)
                if event:
                    yield event
            yield {"type": "content", "text": content or ""}
            return
        for raw in resp:
            line = raw.decode("utf-8", "replace").strip()
            if not line.startswith("data:"):
                continue
            payload = line[5:].strip()
            if payload == "[DONE]":
                break
            try:
                chunk = json.loads(payload)
            except ValueError:
                continue
            choices = chunk.get("choices") or []
            if not choices:
                continue
            delta = choices[0].get("delta") or {}
            # 思考过程:不同网关字段名不一(reasoning_content /
            # reasoning / thinking),有就单独成段产出,由上层决定
            # 展示;正文仍走 content。多模态模型直接返回的图片
            # (delta.images)单独成图,不混进正文。
            reasoning = _reasoning_text(
                delta.get("reasoning_content")
                or delta.get("reasoning")
                or delta.get("thinking"))
            if reasoning:
                yield {"type": "reasoning", "text": reasoning}
            for entry in delta.get("images") or []:
                event = _image_event(entry)
                if event:
                    yield event
            text = delta.get("content")
            if text:
                yield {"type": "content", "text": text}
    finally:
        resp.close()


def _sniff_image_mime(data: bytes) -> str:
    """按文件头魔数识别图片 mime(与 attachments 的识别口径一致)。"""
    if data.startswith(b"\x89PNG\r\n\x1a\n"):
        return "image/png"
    if data.startswith(b"\xff\xd8\xff"):
        return "image/jpeg"
    if data.startswith((b"GIF87a", b"GIF89a")):
        return "image/gif"
    if data[:4] == b"RIFF" and data[8:12] == b"WEBP":
        return "image/webp"
    return ""


def generate_image(base_url: str, api_key: str, model: str,
                   prompt: str, timeout: float = 180.0):
    """文生图:POST {base_url}/images/generations(OpenAI 兼容)。

    返回 (图片字节, mime, revised_prompt):响应 data[0] 有 b64_json
    时直接解码;只有 url 时再带 UA 下载图片字节(部分网关的图片
    地址也在 Cloudflare 后面,UA 同样不能省)。两种形状都没有时
    抛 RuntimeError 并带上游响应摘要,便于定位。
    """
    url = base_url.rstrip("/") + "/images/generations"
    body = {"model": model, "prompt": prompt, "n": 1}
    req = urllib.request.Request(
        url,
        data=json.dumps(body).encode("utf-8"),
        headers={
            "Content-Type": "application/json",
            "Authorization": f"Bearer {api_key}",
            "User-Agent": _USER_AGENT,
        },
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        data = json.loads(resp.read().decode("utf-8"))
    items = data.get("data") or []
    if not items or not isinstance(items[0], dict):
        raise RuntimeError(
            "图片生成接口未返回图片数据:"
            + json.dumps(data, ensure_ascii=False)[:300])
    item = items[0]
    revised = item.get("revised_prompt") or ""
    b64 = item.get("b64_json")
    if b64:
        raw = base64.b64decode(b64)
        return raw, _sniff_image_mime(raw) or "image/png", revised
    image_url = item.get("url")
    if image_url:
        dl = urllib.request.Request(
            image_url, headers={"User-Agent": _USER_AGENT},
            method="GET")
        with urllib.request.urlopen(dl, timeout=timeout) as resp:
            raw = resp.read()
            content_type = resp.headers.get_content_type()
        mime = content_type if (content_type or "").startswith(
            "image/") else (_sniff_image_mime(raw) or "image/png")
        return raw, mime, revised
    raise RuntimeError(
        "图片生成接口未返回图片数据:"
        + json.dumps(item, ensure_ascii=False)[:300])


# 多模态探针测试图:64×64 不透明纯色 PNG(与 .NET 探针同图,避免
# 过小或透明图片被部分模型服务以格式理由拒绝)。
PROBE_IMAGE_BASE64 = (
    "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAIAAAAlC+aJAAAAT0lEQVR42u3PQQkA"
    "AAgEsOtkJ9Maygi+hcEKLNXzWgQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQ"
    "EBAQEBAQEBAQEBAQEBAQEBAQELgsr4FFLLcKZHQAAAABJRU5ErkJggg==")

_IMAGE_KEYWORDS = ("image", "vision", "multimodal", "multi-modal",
                   "image_url", "visual", "图片", "图像", "视觉",
                   "多模态")
_NEGATIONS = ("not supported", "unsupported", "does not support",
              "doesn't support", "is not supported", "not capable",
              "cannot", "can't", "text-only", "text only",
              "不支持", "不具备", "无法处理", "不能处理")


def probe_multimodal(base_url: str, api_key: str, model: str,
                     timeout: float = 30.0) -> dict:
    """多模态自动检测(同 .NET AiModelMultimodalProbeService 口径):
    给模型发一张小测试图,按响应分类。返回
    {"outcome": "supported"|"not_supported"|"failed",
     "reason": 无法判定/不支持时的说明}。
    """
    messages = [{
        "role": "user",
        "content": [
            {"type": "text", "text": "这张图片里有什么?一句话回答。"},
            {"type": "image_url", "image_url": {
                "url": f"data:image/png;base64,{PROBE_IMAGE_BASE64}"}},
        ],
    }]
    try:
        chat_messages(base_url, api_key, model, messages,
                      timeout=timeout)
        return {"outcome": "supported", "reason": ""}
    except Exception as e:
        detail = str(e)
        # urllib 的 HTTPError 正文不在 str 里,尽量取出上游错误文本
        body = ""
        read = getattr(e, "read", None)
        if callable(read):
            try:
                body = read().decode("utf-8", "replace")
            except Exception:
                body = ""
        text = f"{detail} {body}".lower()
        if any(k in text for k in _IMAGE_KEYWORDS) and \
                any(n in text for n in _NEGATIONS):
            # 再用纯文本确认端点本身可用,避免端点故障误判为不支持
            try:
                chat_messages(base_url, api_key, model,
                              [{"role": "user", "content": "回复:ok"}],
                              timeout=timeout)
            except Exception as e2:
                return {"outcome": "failed",
                        "reason": f"纯文本复核也失败:{e2}"}
            return {"outcome": "not_supported",
                    "reason": (body or detail)[:300]}
        return {"outcome": "failed", "reason": (body or detail)[:300]}


def chat(base_url: str, api_key: str, model: str,
         system: str, user: str, timeout: float = 120.0) -> str:
    """单轮对话(系统提示 + 一条用户消息),信号生成等场景用。"""
    return chat_messages(
        base_url, api_key, model,
        [{"role": "system", "content": system},
         {"role": "user", "content": user}],
        timeout=timeout)


def parse_signal_json(text: str) -> dict:
    """从模型回复中提取 JSON 对象(容忍代码围栏和前后缀文字)。"""
    start = text.find("{")
    end = text.rfind("}")
    if start < 0 or end <= start:
        raise ValueError("模型回复中没有 JSON 对象")
    return json.loads(text[start:end + 1])
