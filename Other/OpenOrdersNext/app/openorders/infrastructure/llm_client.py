# -*- coding: utf-8 -*-
"""
大模型客户端 —— OpenAI 兼容 /chat/completions(标准库 urllib 实现)。
供应方在 ai_providers 表里配置(base_url / api_key / model),
可接 muse2api 网关、OpenAI、DeepSeek 等任意兼容端点。
注意:走 muse2api 时它不支持 tool_calls,这里只用普通对话补全,不受影响。
思考等级(reasoning_effort)按上游实际支持的列表自适应:见
parse_supported_reasoning_efforts / clamp_reasoning_effort。
"""

from __future__ import annotations

import base64
import json
import re
import urllib.error
import urllib.request


class LlmHttpError(RuntimeError):
    """上游大模型接口返回非 2xx HTTP 状态码时的结构化异常。"""

    def __init__(self, status_code: int, body: str, message: str = ""):
        self.status_code = int(status_code)
        self.body = body or ""
        super().__init__(
            message or f"HTTP {self.status_code}: {self.body[:300]}")


_TOOLS_UNSUPPORTED_MARKERS = (
    "tool", "function", "tool_choice", "not supported", "unsupported",
    "unrecognized", "unknown field", "extra_forbidden", "extra inputs",
    "不支持",
)
_REASONING_EFFORT_UNSUPPORTED_MARKERS = (
    "reasoning_effort", "reasoning effort", "unknown field",
    "extra_forbidden", "extra inputs", "unrecognized", "not supported",
    "unsupported", "invalid", "不支持",
)


_EFFORT_ORDER = (
    "none", "minimal", "low", "medium", "high", "xhigh", "max", "ultra",
)
_SUPPORTED_VALUES_RE = re.compile(
    r"supported values are:\s*([^\"\n]+)", re.IGNORECASE)


def parse_supported_reasoning_efforts(exc: Exception) -> list[str]:
    """从上游错误里解析它声明支持的思考等级列表。

    形如:Invalid value: 'ultra'. Supported values are: 'none', 'minimal',
    'low', 'medium', 'high', 'xhigh', and 'max'.
    解析不到、或解析出的词不全是已知等级时返回空列表。
    """
    if not isinstance(exc, LlmHttpError):
        return []
    m = _SUPPORTED_VALUES_RE.search(f"{exc} {exc.body}")
    if not m:
        return []
    tokens = [t.strip().lower()
              for t in re.findall(r"'([^']+)'", m.group(1))]
    known = [t for t in tokens if t in _EFFORT_ORDER]
    if len(known) < 2 or len(known) != len(tokens):
        return []
    return [v for v in _EFFORT_ORDER if v in known]


def clamp_reasoning_effort(effort: str, supported) -> str:
    """把请求的思考等级收敛到支持列表内最接近的一档(不高于请求值优先)。"""
    eff = str(effort or "").strip().lower()
    sup = [v for v in _EFFORT_ORDER
           if v in {str(x or "").strip().lower()
                    for x in (supported or [])}]
    if not eff or not sup:
        return ""
    if eff in sup:
        return eff
    rank = (_EFFORT_ORDER.index(eff) if eff in _EFFORT_ORDER
            else len(_EFFORT_ORDER))
    lower = [v for v in sup if _EFFORT_ORDER.index(v) < rank]
    return lower[-1] if lower else sup[0]


def is_tools_unsupported_error(exc: Exception) -> bool:
    """判断异常是否因上游网关/模型不支持 OpenAI tools/tool_calls 导致。"""
    if not isinstance(exc, LlmHttpError):
        return False
    if exc.status_code in (400, 422):
        return True
    if exc.status_code in (404, 500, 501):
        text = f"{exc} {exc.body}".lower()
        return any(m in text for m in _TOOLS_UNSUPPORTED_MARKERS)
    return False


def is_reasoning_effort_unsupported_error(exc: Exception) -> bool:
    """判断异常是否因上游网关/模型不接受 reasoning_effort 字段导致。"""
    if not isinstance(exc, LlmHttpError):
        return False
    if exc.status_code not in (400, 422):
        return False
    text = f"{exc} {exc.body}".lower()
    if "reasoning_effort" in text or "reasoning effort" in text:
        return True
    if ("reasoning" in text or "effort" in text) and any(
            m in text for m in _REASONING_EFFORT_UNSUPPORTED_MARKERS):
        return True
    if parse_supported_reasoning_efforts(exc):
        return True
    return False


def _urlopen(req: urllib.request.Request, timeout: float):
    try:
        return urllib.request.urlopen(req, timeout=timeout)
    except urllib.error.HTTPError as e:
        detail = ""
        if e.fp is not None:
            try:
                detail = e.read().decode("utf-8", "replace")
            except Exception:
                detail = ""
        raise LlmHttpError(
            e.code, detail,
            f"HTTP {e.code}: {(detail or str(e))[:300]}") from e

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


def list_models_detailed(base_url: str, api_key: str,
                         timeout: float = 20.0) -> list[dict]:
    """拉供应方的模型列表与元数据(context_window/reasoning_efforts 等):
    GET {base_url}/models(OpenAI 兼容)。"""
    url = base_url.rstrip("/") + "/models"
    headers = {"User-Agent": _USER_AGENT}
    if api_key:
        headers["Authorization"] = f"Bearer {api_key}"
    req = urllib.request.Request(url, headers=headers, method="GET")
    with _urlopen(req, timeout=timeout) as resp:
        data = json.loads(resp.read().decode("utf-8"))
    by_id: dict[str, dict] = {}
    for item in data.get("data", []):
        if not isinstance(item, dict):
            continue
        mid = str(item.get("id") or "").strip()
        if not mid or mid in by_id:
            continue
        ctx = 0
        for key in ("context_length", "context_window",
                    "max_context_length", "input_token_limit",
                    "max_model_len"):
            val = item.get(key)
            if val:
                try:
                    ctx = int(val)
                    break
                except (TypeError, ValueError):
                    pass
        raw_efforts = (item.get("supported_reasoning_efforts")
                       or item.get("reasoning_efforts") or [])
        efforts = []
        if isinstance(raw_efforts, list):
            for e in raw_efforts:
                if isinstance(e, str) and e.strip():
                    efforts.append(e.strip().lower())
                elif isinstance(e, dict) and e.get("effort"):
                    efforts.append(str(e["effort"]).strip().lower())
        by_id[mid] = {
            "name": mid,
            "display_name": str(item.get("display_name")
                                or item.get("name") or mid).strip() or mid,
            "context_window": max(0, ctx),
            "reasoning_efforts": efforts,
        }
    return [by_id[k] for k in sorted(by_id)]


def list_models(base_url: str, api_key: str,
                timeout: float = 20.0) -> list[str]:
    """拉供应方的模型列表:GET {base_url}/models(OpenAI 兼容)。"""
    return [m["name"] for m in list_models_detailed(
        base_url, api_key, timeout=timeout)]


def _normalize_message_tool_calls(message: dict) -> list[dict]:
    """从非流式响应 message 中提取规范化的 OpenAI tool_calls 列表。"""
    raw_calls = message.get("tool_calls") or []
    out: list[dict] = []
    if isinstance(raw_calls, list):
        for idx, tc in enumerate(raw_calls):
            if not isinstance(tc, dict):
                continue
            fn = tc.get("function") or {}
            name = str(fn.get("name") or "").strip()
            if not name:
                continue
            args = fn.get("arguments")
            if isinstance(args, dict):
                args_str = json.dumps(args, ensure_ascii=False)
            else:
                args_str = str(args or "")
            out.append({
                "id": str(tc.get("id") or f"call_{idx}"),
                "type": "function",
                "function": {"name": name, "arguments": args_str},
            })
    if not out and isinstance(message.get("function_call"), dict):
        fc = message["function_call"]
        name = str(fc.get("name") or "").strip()
        if name:
            args = fc.get("arguments")
            args_str = (json.dumps(args, ensure_ascii=False)
                        if isinstance(args, dict) else str(args or ""))
            out.append({
                "id": "call_0",
                "type": "function",
                "function": {"name": name, "arguments": args_str},
            })
    return out


def chat_messages_turn(base_url: str, api_key: str, model: str,
                       messages: list[dict], timeout: float = 120.0,
                       temperature: float = 0.2,
                       tools: list[dict] | None = None,
                       reasoning_effort: str = "") -> dict:
    """单轮非流式对话补全,返回结构化结果:
    {"content", "reasoning", "tool_calls", "has_reasoning_content_field"}。"""
    url = base_url.rstrip("/") + "/chat/completions"
    body: dict = {
        "model": model,
        "messages": messages,
        "temperature": temperature,
    }
    if tools:
        body["tools"] = tools
        body["tool_choice"] = "auto"
    effort = str(reasoning_effort or "").strip().lower()
    if effort and effort != "auto":
        body["reasoning_effort"] = effort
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
    with _urlopen(req, timeout=timeout) as resp:
        data = json.loads(resp.read().decode("utf-8"))
    message = (data.get("choices") or [{}])[0].get("message") or {}
    reasoning_parts: list[str] = []
    content_parts: list[str] = []
    has_rc_field = bool(message.get("reasoning_content"))
    structured_reasoning = _extract_reasoning(message)
    if structured_reasoning:
        reasoning_parts.append(structured_reasoning)
    splitter = _ThinkTagSplitter()
    for event in _iter_content_events(message.get("content"), splitter):
        if event["type"] == "reasoning":
            reasoning_parts.append(event["text"])
        elif event["type"] == "content":
            content_parts.append(event["text"])
    for kind, text in splitter.flush():
        if kind == "reasoning":
            reasoning_parts.append(text)
        else:
            content_parts.append(text)
    return {
        "content": "".join(content_parts),
        "reasoning": "".join(reasoning_parts),
        "tool_calls": _normalize_message_tool_calls(message),
        "has_reasoning_content_field": has_rc_field,
    }


def chat_messages_detailed(base_url: str, api_key: str, model: str,
                           messages: list[dict], timeout: float = 120.0,
                           temperature: float = 0.2,
                           reasoning_effort: str = "") -> tuple[str, str]:
    """多轮对话补全:返回 (正文文本, 思考过程文本)。
    兼容结构化字段(reasoning_content/reasoning/thinking/reasoning_details)
    以及正文内联的 <think>/<thinking>/<thought> 标签。"""
    turn = chat_messages_turn(
        base_url, api_key, model, messages,
        timeout=timeout, temperature=temperature,
        reasoning_effort=reasoning_effort)
    return turn["content"], turn["reasoning"]


def chat_messages(base_url: str, api_key: str, model: str,
                  messages: list[dict], timeout: float = 120.0,
                  temperature: float = 0.2) -> str:
    """多轮对话补全:messages 为 [{role, content}, ...],返回回复文本。"""
    content, _ = chat_messages_detailed(
        base_url, api_key, model, messages,
        timeout=timeout, temperature=temperature)
    return content


_REASONING_KEYS = ("reasoning_content", "reasoning", "thinking",
                   "reasoning_details", "thought")
_THINK_OPEN_TAGS = ("<think>", "<thinking>", "<thought>", "<analysis>")
_THINK_MAX_OPEN_LEN = max(len(t) for t in _THINK_OPEN_TAGS)


def _reasoning_text(value) -> str:
    """思考过程字段归一:兼容字符串、字典对象与数组(如 reasoning_details)。"""
    if isinstance(value, str):
        return value
    if isinstance(value, dict):
        for key in ("text", "content", "thinking", "summary",
                    "reasoning", "reasoning_content"):
            val = value.get(key)
            if val:
                extracted = _reasoning_text(val)
                if extracted:
                    return extracted
        return ""
    if isinstance(value, (list, tuple)):
        parts = [_reasoning_text(item) for item in value]
        return "".join(p for p in parts if p)
    return ""


def _extract_reasoning(obj: dict) -> str:
    """从 message 或 delta 字典中提取思考过程文本(按优先级取首个非空字段)。"""
    if not isinstance(obj, dict):
        return ""
    for key in _REASONING_KEYS:
        val = obj.get(key)
        if val:
            text = _reasoning_text(val)
            if text:
                return text
    return ""


class _ThinkTagSplitter:
    """流式/整段共用的内联思考标签拆分器。

    把部分模型/网关写在 content 里的 <think>...</think>、
    <thinking>...</thinking>、<thought>...</thought> 无缝拆分为
    reasoning 与 content 两路增量,正确处理跨 chunk 截断的标签。
    """

    def __init__(self) -> None:
        self._in_think = False
        self._close_tag = ""
        self._buf = ""
        self._trim_leading_nl = False

    def _emit_content(self, text: str, out: list[tuple[str, str]]) -> None:
        if not text:
            return
        if self._trim_leading_nl:
            text = text.lstrip("\r\n")
            if not text:
                return
            self._trim_leading_nl = False
        out.append(("content", text))

    def feed(self, chunk: str) -> list[tuple[str, str]]:
        if not chunk:
            return []
        self._buf += chunk
        out: list[tuple[str, str]] = []
        while self._buf:
            lower = self._buf.lower()
            if not self._in_think:
                best_pos = -1
                best_tag = ""
                for tag in _THINK_OPEN_TAGS:
                    pos = lower.find(tag)
                    if pos >= 0 and (best_pos < 0 or pos < best_pos):
                        best_pos = pos
                        best_tag = tag
                if best_pos >= 0:
                    if best_pos > 0:
                        self._emit_content(self._buf[:best_pos], out)
                    self._buf = self._buf[best_pos + len(best_tag):]
                    self._in_think = True
                    self._close_tag = "</" + best_tag[1:]
                    continue
                # 保留末尾可能构成未闭合开标签的片段,其余立即放出
                tail_start = max(0, len(self._buf) - (_THINK_MAX_OPEN_LEN - 1))
                lt = self._buf.rfind("<", tail_start)
                if lt >= 0:
                    tail_lower = lower[lt:]
                    if any(t.startswith(tail_lower) for t in _THINK_OPEN_TAGS):
                        if lt > 0:
                            self._emit_content(self._buf[:lt], out)
                        self._buf = self._buf[lt:]
                        break
                self._emit_content(self._buf, out)
                self._buf = ""
                break
            else:
                pos = lower.find(self._close_tag)
                if pos >= 0:
                    if pos > 0:
                        out.append(("reasoning", self._buf[:pos]))
                    self._buf = self._buf[pos + len(self._close_tag):]
                    self._in_think = False
                    self._close_tag = ""
                    self._trim_leading_nl = True
                    continue
                tail_start = max(0, len(self._buf) - (len(self._close_tag) - 1))
                lt = self._buf.rfind("<", tail_start)
                if lt >= 0:
                    tail_lower = lower[lt:]
                    if self._close_tag.startswith(tail_lower):
                        if lt > 0:
                            out.append(("reasoning", self._buf[:lt]))
                        self._buf = self._buf[lt:]
                        break
                out.append(("reasoning", self._buf))
                self._buf = ""
                break
        return out

    def flush(self) -> list[tuple[str, str]]:
        if not self._buf:
            return []
        out: list[tuple[str, str]] = []
        if self._in_think:
            out.append(("reasoning", self._buf))
        else:
            self._emit_content(self._buf, out)
        self._buf = ""
        return out


def _iter_content_events(content, splitter: _ThinkTagSplitter):
    """把字符串或多段列表形态的 content 拆成 reasoning / content / image 事件。"""
    if isinstance(content, str):
        for kind, text in splitter.feed(content):
            yield {"type": kind, "text": text}
        return
    if not isinstance(content, list):
        return
    for part in content:
        if isinstance(part, str):
            for kind, text in splitter.feed(part):
                yield {"type": kind, "text": text}
            continue
        if not isinstance(part, dict):
            continue
        ptype = str(part.get("type") or "").lower()
        if (ptype in ("thinking", "reasoning", "thought", "reasoning_content")
                or part.get("thought") is True):
            text = _reasoning_text(part)
            if text:
                yield {"type": "reasoning", "text": text}
            continue
        if ptype in ("text", "output_text"):
            text = part.get("text") or ""
            if text:
                for kind, seg in splitter.feed(str(text)):
                    yield {"type": kind, "text": seg}
            continue
        event = _image_event(part)
        if event:
            yield event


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
                         temperature: float = 0.2,
                         tools: list[dict] | None = None,
                         reasoning_effort: str = ""):
    """流式对话补全:逐段 yield {"type": "content"|"reasoning",
    "text": ...}、{"type": "image", "data": bytes, "mime": ...} 或
    流结束时的 {"type": "tool_calls", "tool_calls": [...]}
    (OpenAI 兼容 SSE;reasoning 为模型思考过程增量,兼容
    reasoning_content / reasoning / thinking / reasoning_details 及
    正文内联 <think> 标签;tool_calls 为本轮模型发起的完整工具调用列表)。

    上游忽略 stream 参数、直接返回整段 JSON 时也能兼容(整段作为
    一次增量产出)。生成器被提前关闭(前端取消)时关闭上游连接,
    不再继续读取。
    """
    url = base_url.rstrip("/") + "/chat/completions"
    body: dict = {
        "model": model,
        "messages": messages,
        "temperature": temperature,
        "stream": True,
    }
    if tools:
        body["tools"] = tools
        body["tool_choice"] = "auto"
    effort = str(reasoning_effort or "").strip().lower()
    if effort and effort != "auto":
        body["reasoning_effort"] = effort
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
    resp = _urlopen(req, timeout=timeout)
    try:
        splitter = _ThinkTagSplitter()
        content_type = resp.headers.get_content_type()
        if content_type != "text/event-stream":
            data = json.loads(resp.read().decode("utf-8"))
            message = (data.get("choices") or [{}])[0].get("message") or {}
            has_rc = bool(message.get("reasoning_content"))
            reasoning = _extract_reasoning(message)
            if reasoning:
                yield {"type": "reasoning", "text": reasoning,
                       "raw_field": has_rc}
            for event in _iter_content_events(message.get("content"), splitter):
                yield event
            for kind, seg in splitter.flush():
                yield {"type": kind, "text": seg}
            for entry in message.get("images") or []:
                event = _image_event(entry)
                if event:
                    yield event
            tool_calls = _normalize_message_tool_calls(message)
            if tool_calls:
                yield {"type": "tool_calls", "tool_calls": tool_calls}
            return
        pending_tools: dict[int, dict] = {}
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
            # 思考过程:兼容不同网关字段名(reasoning_content / reasoning /
            # thinking / reasoning_details / thought)以及 content 里的
            # 内联 <think> 标签。多模态模型直接返回的图片(delta.images)
            # 单独成图,不混进正文。
            has_rc = bool(delta.get("reasoning_content")
                          or choices[0].get("reasoning_content"))
            reasoning = _extract_reasoning(delta) or _extract_reasoning(choices[0])
            if reasoning:
                yield {"type": "reasoning", "text": reasoning,
                       "raw_field": has_rc}
            for entry in delta.get("images") or []:
                event = _image_event(entry)
                if event:
                    yield event
            if "content" in delta and delta["content"] is not None:
                for event in _iter_content_events(delta["content"], splitter):
                    yield event
            # 流式 tool_calls 增量拼接(兼容标准 index 增量与老式 function_call)
            delta_tools = delta.get("tool_calls")
            if isinstance(delta_tools, list):
                for pos, tc in enumerate(delta_tools):
                    if not isinstance(tc, dict):
                        continue
                    idx = tc.get("index")
                    if not isinstance(idx, int):
                        idx = pos
                    slot = pending_tools.setdefault(idx, {
                        "id": "", "type": "function",
                        "function": {"name": "", "arguments": ""},
                    })
                    if tc.get("id"):
                        slot["id"] = str(tc["id"])
                    fn = tc.get("function") or {}
                    if isinstance(fn, dict):
                        fn_name = fn.get("name")
                        if fn_name:
                            fn_name = str(fn_name)
                            if slot["function"]["name"] != fn_name:
                                slot["function"]["name"] += fn_name
                        fn_args = fn.get("arguments")
                        if fn_args is not None:
                            if isinstance(fn_args, dict):
                                slot["function"]["arguments"] += json.dumps(
                                    fn_args, ensure_ascii=False)
                            else:
                                slot["function"]["arguments"] += str(fn_args)
            elif isinstance(delta.get("function_call"), dict):
                fc = delta["function_call"]
                slot = pending_tools.setdefault(0, {
                    "id": "call_0", "type": "function",
                    "function": {"name": "", "arguments": ""},
                })
                if fc.get("name"):
                    fn_name = str(fc["name"])
                    if slot["function"]["name"] != fn_name:
                        slot["function"]["name"] += fn_name
                if fc.get("arguments") is not None:
                    slot["function"]["arguments"] += str(fc["arguments"])
        for kind, seg in splitter.flush():
            yield {"type": kind, "text": seg}
        if pending_tools:
            assembled = []
            for idx in sorted(pending_tools):
                item = pending_tools[idx]
                if not item["function"]["name"]:
                    continue
                if not item["id"]:
                    item["id"] = f"call_{idx}"
                assembled.append(item)
            if assembled:
                yield {"type": "tool_calls", "tool_calls": assembled}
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
