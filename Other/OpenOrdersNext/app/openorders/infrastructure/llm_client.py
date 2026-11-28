# -*- coding: utf-8 -*-
"""
大模型客户端 —— OpenAI 兼容 /chat/completions(标准库 urllib 实现)。
供应方在 ai_providers 表里配置(base_url / api_key / model),
可接 muse2api 网关、OpenAI、DeepSeek 等任意兼容端点。
注意:走 muse2api 时它不支持 tool_calls,这里只用普通对话补全,不受影响。
"""

from __future__ import annotations

import json
import urllib.request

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
    headers = {}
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
        },
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        data = json.loads(resp.read().decode("utf-8"))
    return data["choices"][0]["message"]["content"]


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
