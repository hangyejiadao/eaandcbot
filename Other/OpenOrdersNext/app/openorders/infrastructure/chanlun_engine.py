# -*- coding: utf-8 -*-
"""内嵌 Chanlun-Engine（缠论引擎）适配器（Apache-2.0）。

职责：
  1. 定位并按需加载内嵌的 Chanlun-Engine 21 模块 Python 核心（local-0.21.1）与
     前端研判台静态资源（默认在 app/chanlun_engine，打包后在 _internal/chanlun_engine，
     亦支持 OPENORDERS_CHANLUN_DIR 或仓库根 chanlun-source 覆盖）；
  2. 加载前校验 engine/manifest.json 中全部 21 个核心 Python 模块的 SHA-256 指纹；
  3. 提供原生 CPython 执行入口（request_json / pattern_trace_json）与按浏览器会话
     隔离的增量 EngineSession 池，替代 14MB 浏览器 Pyodide WASM 运行时，实现毫秒级
     启动与原生计算速度；
  4. 按 asset-manifest.json 白名单安全托管研判台静态资源，并为 index.html 注入同源
     外部桥接脚本（openorders-engine-client.js + openorders-bridge.js），100% 遵守
     上游严格的 Content-Security-Policy；
  5. 提供 MT5 已收盘 K 线到 Chanlun-Engine 标准数据契约（30m/60m/1d/1w）的转换、
     完整结构计算与结构摘要提取（明确保留 order_authorized=false / strict_original=false）。
"""

from __future__ import annotations

import datetime as dt
import hashlib
import importlib
import json
import math
import mimetypes
import os
import re
import sys
import threading
import time
from collections import OrderedDict
from pathlib import Path
from typing import Any, Iterator

_MIME_OVERRIDES = {
    ".html": "text/html; charset=utf-8",
    ".js": "application/javascript; charset=utf-8",
    ".mjs": "application/javascript; charset=utf-8",
    ".css": "text/css; charset=utf-8",
    ".json": "application/json; charset=utf-8",
    ".webmanifest": "application/manifest+json; charset=utf-8",
    ".svg": "image/svg+xml",
    ".png": "image/png",
    ".jpg": "image/jpeg",
    ".jpeg": "image/jpeg",
    ".webp": "image/webp",
    ".ico": "image/x-icon",
    ".csv": "text/csv; charset=utf-8",
    ".md": "text/markdown; charset=utf-8",
    ".txt": "text/plain; charset=utf-8",
    ".wasm": "application/wasm",
}

# MT5 周期与 Chanlun-Engine 支持周期（30m/60m/1d/1w）的双向映射
CHANLUN_TF_SPECS: dict[str, dict[str, Any]] = {
    "30m": {
        "chanlun_tf": "30m",
        "mt5_tf_name": "M30",
        "mt5_tf_code": 30,
        "semantics": "bar_open",
        "duration_sec": 1800,
        "label": "30分钟",
    },
    "60m": {
        "chanlun_tf": "60m",
        "mt5_tf_name": "H1",
        "mt5_tf_code": 16385,
        "semantics": "bar_open",
        "duration_sec": 3600,
        "label": "60分钟",
    },
    "1d": {
        "chanlun_tf": "1d",
        "mt5_tf_name": "D1",
        "mt5_tf_code": 16408,
        "semantics": "bar_close",
        "duration_sec": 86400,
        "label": "日线",
    },
    "1w": {
        "chanlun_tf": "1w",
        "mt5_tf_name": "W1",
        "mt5_tf_code": 32769,
        "semantics": "bar_close",
        "duration_sec": 604800,
        "label": "周线",
    },
}

_TF_ALIASES = {
    "30m": "30m", "m30": "30m",
    "60m": "60m", "h1": "60m", "1h": "60m",
    "1d": "1d", "d1": "1d",
    "1w": "1w", "w1": "1w",
}

_SAFE_ID_RE = re.compile(r"[^A-Za-z0-9_-]+")

# 注入给 /chanlun/index.html 的同源原生引擎客户端（替代 Pyodide Worker）
_OPENORDERS_ENGINE_CLIENT_JS = r"""(function(){
  'use strict';
  const ENGINE_URL = '/api/chanlun/engine';
  const TRACE_URL = '/api/chanlun/engine/trace-pattern';

  function makeSessionId() {
    if (window.crypto && typeof window.crypto.randomUUID === 'function') {
      return window.crypto.randomUUID();
    }
    return 'oo-' + Date.now().toString(36) + '-' + Math.random().toString(36).slice(2, 10);
  }

  class LocalEngine {
    constructor(onStatus, {autoStart = true} = {}) {
      this.onStatus = onStatus;
      this.sequence = 0;
      this.pending = new Map();
      this.ready = false;
      this.failed = false;
      this.failure = null;
      this.recoverOnSnapshot = false;
      this.audit = null;
      this.auditGeneration = 0;
      this.worker = null;
      this.sessionId = makeSessionId();
      if (autoStart) this.start();
    }

    start() {
      this.failed = false;
      this.ready = false;
      this.failure = null;
      this.recoverOnSnapshot = false;
      this.onStatus('loading', '正在连接 OpenOrders 原生缠论计算引擎…');
      fetch('/api/chanlun/status', {credentials: 'same-origin'})
        .then(async (resp) => {
          const data = await resp.json().catch(() => ({}));
          if (!resp.ok || !data.online) {
            throw new Error(data.error || data.detail || '服务端缠论引擎尚未就绪');
          }
          this.failed = false;
          this.ready = true;
          this.onStatus('ready', '服务端原生引擎已就绪 · ' + (data.engine_version || 'local-0.21.1'));
        })
        .catch((err) => {
          this.failed = true;
          this.ready = false;
          this.failure = err;
          this.recoverOnSnapshot = true;
          this.onStatus('error', err.message || '服务端缠论引擎连接失败');
        });
    }

    async _runTracePattern(request, {signal, onProgress} = {}) {
      const resp = await fetch(TRACE_URL, {
        method: 'POST',
        credentials: 'same-origin',
        headers: {
          'Content-Type': 'application/json',
          'X-Chanlun-Session': this.sessionId,
        },
        body: JSON.stringify(request),
        signal,
      });
      if (!resp.ok) {
        const text = await resp.text().catch(() => '');
        let detail = text || ('HTTP ' + resp.status);
        try {
          const parsed = JSON.parse(text);
          detail = parsed.detail || parsed.error || detail;
        } catch {}
        throw new Error(detail);
      }
      if (!resp.body || typeof resp.body.getReader !== 'function') {
        const text = await resp.text();
        let finalResult = null;
        for (const line of text.split('\n')) {
          const trimmed = line.trim();
          if (!trimmed) continue;
          const ev = JSON.parse(trimmed);
          if (ev.type === 'progress') onProgress?.(ev);
          else if (ev.type === 'result') finalResult = ev.result;
          else if (ev.type === 'error') throw new Error(ev.message || '历史核验失败');
        }
        if (finalResult === null) throw new Error('首次记录核验未返回完整结果。');
        return finalResult;
      }
      const reader = resp.body.getReader();
      const decoder = new TextDecoder();
      let buffer = '';
      let finalResult = null;
      while (true) {
        const {done, value} = await reader.read();
        if (done) break;
        buffer += decoder.decode(value, {stream: true});
        let nl;
        while ((nl = buffer.indexOf('\n')) >= 0) {
          const line = buffer.slice(0, nl).trim();
          buffer = buffer.slice(nl + 1);
          if (!line) continue;
          const ev = JSON.parse(line);
          if (ev.type === 'progress') onProgress?.(ev);
          else if (ev.type === 'result') finalResult = ev.result;
          else if (ev.type === 'error') throw new Error(ev.message || '历史核验失败');
        }
      }
      const tail = buffer.trim();
      if (tail) {
        const ev = JSON.parse(tail);
        if (ev.type === 'result') finalResult = ev.result;
        else if (ev.type === 'error') throw new Error(ev.message || '历史核验失败');
      }
      if (finalResult === null) throw new Error('首次记录核验未返回完整结果。');
      return finalResult;
    }

    run(request, {observe = true, module, signal, onProgress, priority = 'foreground'} = {}) {
      const abortError = () => Object.assign(new Error('历史核验已取消'), {name: 'AbortError'});
      if (signal?.aborted) return Promise.reject(abortError());
      const isSnapshot = Boolean(
        request.payload && (!request.action || request.action === 'snapshot' || request.action === 'incremental_snapshot')
      );
      const input = isSnapshot
        ? {...request, action: observe ? 'incremental_snapshot' : 'snapshot'}
        : request;
      const generation = this.auditGeneration;

      if (input.action === 'trace_pattern') {
        return this._runTracePattern(input, {signal, onProgress});
      }

      const controller = new AbortController();
      const onOuterAbort = () => controller.abort();
      signal?.addEventListener('abort', onOuterAbort, {once: true});
      const timeoutId = setTimeout(() => controller.abort(), 90000);

      return fetch(ENGINE_URL, {
        method: 'POST',
        credentials: 'same-origin',
        headers: {
          'Content-Type': 'application/json',
          'X-Chanlun-Session': this.sessionId,
        },
        body: JSON.stringify(input),
        signal: controller.signal,
      })
        .then(async (resp) => {
          const data = await resp.json().catch(() => null);
          if (!resp.ok || !data || data.ok === false) {
            const msg = (data && (data.error || data.detail)) || ('服务端计算失败 (HTTP ' + resp.status + ')');
            throw new Error(msg);
          }
          if (!this.ready) {
            this.ready = true;
            this.failed = false;
            this.onStatus('ready', '服务端原生引擎已就绪');
          }
          if (data.audit && observe && isSnapshot && generation === this.auditGeneration) {
            this.audit = data.audit;
          }
          return data.result;
        })
        .catch((err) => {
          if (signal?.aborted) throw abortError();
          if (err && err.name === 'AbortError') {
            throw new Error('服务端缠论计算超时，请缩短周期或减少 K 线数量后重试。');
          }
          throw err;
        })
        .finally(() => {
          clearTimeout(timeoutId);
          signal?.removeEventListener('abort', onOuterAbort);
        });
    }

    exportAudit() {
      return this.run({action: 'session_ledger'}, {observe: false});
    }

    resetSession() {
      this.audit = null;
      this.auditGeneration++;
      return this.run({action: 'reset_session'}, {observe: false}).catch(() => ({}));
    }

    retry() {
      this.audit = null;
      this.auditGeneration++;
      this.start();
    }
  }

  window.LocalEngine = LocalEngine;
})();
"""

# 注入给 /chanlun/index.html 的父子页通信桥接脚本（支持从 OpenOrders Vue 顶栏一键导入 MT5 K 线）
_OPENORDERS_BRIDGE_JS = r"""(function(){
  'use strict';

  function postParent(payload) {
    if (window.parent && window.parent !== window) {
      window.parent.postMessage(payload, window.location.origin);
    }
  }

  function waitForWorkbench(timeoutMs) {
    const deadline = Date.now() + (timeoutMs || 15000);
    return new Promise((resolve, reject) => {
      function tick() {
        try {
          if (window.ChanWorkbench && typeof window.ChanWorkbench.importBundle === 'function'
              && window.ChanWorkbench.context()) {
            resolve(window.ChanWorkbench);
            return;
          }
        } catch {}
        if (Date.now() > deadline) {
          reject(new Error('缠论研判台初始化超时，请稍后重试。'));
          return;
        }
        setTimeout(tick, 120);
      }
      tick();
    });
  }

  // 通知父窗口工作台已就绪
  waitForWorkbench(20000)
    .then(() => postParent({type: 'openorders:chanlun-ready'}))
    .catch(() => {});

  window.addEventListener('message', async (event) => {
    if (event.origin !== window.location.origin) return;
    const msg = event.data;
    if (!msg || typeof msg !== 'object') return;

    if (msg.type === 'openorders:import-mt5') {
      const requestId = msg.requestId || '';
      try {
        const wb = await waitForWorkbench(15000);
        if (msg.switchPrimaryModel !== false && typeof wb.setStructureScope === 'function') {
          wb.setStructureScope('primary_model');
        }
        const active = await wb.importBundle(
          msg.dataset,
          Array.isArray(msg.sources) ? msg.sources : [],
          {followLatest: true}
        );
        if (typeof wb.resetChartView === 'function') {
          try { wb.resetChartView(); } catch {}
        }
        postParent({
          type: 'openorders:import-result',
          requestId,
          ok: true,
          datasetId: active?.id || msg.dataset?.id || '',
          instrumentId: active?.instrument_id || msg.dataset?.instrument_id || '',
          timeframe: active?.timeframe || msg.dataset?.timeframe || '',
          bars: active?.bars?.length || 0,
        });
      } catch (err) {
        postParent({
          type: 'openorders:import-result',
          requestId,
          ok: false,
          error: (err && err.message) || String(err),
        });
      }
    }
  });
})();
"""


def normalize_chanlun_timeframe(tf: str) -> dict[str, Any]:
    """将 M30/H1/D1/W1 或 30m/60m/1d/1w 统一解析为 Chanlun-Engine 周期规格。"""
    key = _TF_ALIASES.get((tf or "").strip().lower())
    if not key:
        raise ValueError(
            f"不支持的缠论周期 {tf!r}，当前支持 30m(M30)、60m(H1)、1d(D1)、1w(W1)"
        )
    return CHANLUN_TF_SPECS[key]


def resolve_chanlun_dir() -> Path | None:
    """按优先级定位 Chanlun-Engine 目录（含 engine/product_adapter.py 与 index.html）。"""
    candidates: list[Path] = []
    env_dir = (os.environ.get("OPENORDERS_CHANLUN_DIR") or "").strip()
    if env_dir:
        candidates.append(Path(env_dir))
    if getattr(sys, "frozen", False):
        meipass = getattr(sys, "_MEIPASS", None)
        if meipass:
            candidates.append(Path(meipass) / "chanlun_engine")
        exe_dir = Path(sys.executable).resolve().parent
        candidates.append(exe_dir / "_internal" / "chanlun_engine")
        candidates.append(exe_dir / "chanlun_engine")
    here = Path(__file__).resolve()
    parents = here.parents
    if len(parents) > 2:
        candidates.append(parents[2] / "chanlun_engine")
    if len(parents) > 5:
        candidates.append(parents[5] / "chanlun-source")
    for cand in candidates:
        if ((cand / "engine" / "product_adapter.py").is_file()
                and (cand / "index.html").is_file()):
            return cand.resolve()
    return None


def _friendly_engine_error(exc: BaseException) -> str:
    """将引擎原始异常消息整理为清晰可读的中文/原文说明（对齐 engine-worker.js）。"""
    raw = str(exc or "").strip()
    if not raw:
        return "缠论计算未完成"
    match = re.search(r"bar (\d+)", raw)
    where = f"（第 {int(match.group(1)) + 1} 根附近）" if match else ""
    if "missing bar inside observed CN session interval" in raw:
        return f"数据完整性检查未通过：已观察交易时段内缺少 K 线{where}。"
    if "explicit complete=False" in raw:
        return f"数据包含未完成 K 线{where}，已停止结构标注。"
    if "explicit gap_before=True" in raw:
        return f"原始数据标记了明确缺口{where}，已停止跨缺口标注。"
    return raw[:1200]


def _utc_iso(epoch_sec: int) -> str:
    return (
        dt.datetime.fromtimestamp(int(epoch_sec), tz=dt.timezone.utc)
        .isoformat()
        .replace("+00:00", "Z")
    )


def convert_mt5_bars_to_chanlun(
    bars: list[dict[str, Any]],
    timeframe: str,
) -> list[dict[str, Any]]:
    """将 MT5 closed_bars 转为 Chanlun-Engine 严格合规的 OHLCV 列表。

    - 30m/60m 采用 bar_open（MT5 开盘时间戳 UTC ISO）；
    - 1d/1w 采用 bar_close（开盘时间 + 周期时长 UTC ISO）；
    - 严格过滤非有限值、非法高低价与重复/逆序时间戳，确保通过 bar_integrity 校验。
    """
    spec = normalize_chanlun_timeframe(timeframe)
    duration = int(spec["duration_sec"])
    is_close = spec["semantics"] == "bar_close"

    converted: list[dict[str, Any]] = []
    prev_ts = -1
    for row in bars or []:
        t_raw = row.get("time")
        if t_raw is None:
            continue
        ts = int(t_raw) + (duration if is_close else 0)
        if ts <= prev_ts:
            continue
        try:
            o = float(row["open"])
            h = float(row["high"])
            l = float(row["low"])
            c = float(row["close"])
        except (KeyError, TypeError, ValueError):
            continue
        if not all(math.isfinite(v) for v in (o, h, l, c)):
            continue
        if h < max(o, c, l) or l > min(o, c, h):
            continue
        vol_raw = row.get("tick_volume", row.get("volume"))
        vol: float | None = None
        if vol_raw is not None:
            try:
                vf = float(vol_raw)
                if math.isfinite(vf) and vf >= 0:
                    vol = vf
            except (TypeError, ValueError):
                vol = None
        converted.append({
            "timestamp": _utc_iso(ts),
            "open": o,
            "high": h,
            "low": l,
            "close": c,
            "volume": vol,
            "available_at": None,
        })
        prev_ts = ts
    return converted


def build_mt5_dataset(
    symbol: str,
    timeframe: str,
    bars: list[dict[str, Any]],
    display_name: str | None = None,
) -> dict[str, Any]:
    """组装可直接传入 ChanWorkbench.importBundle 的 Chanlun-Engine 数据集对象。"""
    spec = normalize_chanlun_timeframe(timeframe)
    clean_sym = (symbol or "XAUUSD").strip()[:40] or "XAUUSD"
    chanlun_bars = convert_mt5_bars_to_chanlun(bars, spec["chanlun_tf"])
    if not chanlun_bars:
        raise ValueError(f"{clean_sym} {spec['mt5_tf_name']} 无有效已收盘 K 线")
    safe_sym = _SAFE_ID_RE.sub("_", clean_sym).strip("_") or "SYMBOL"
    sig_src = (
        f"{clean_sym}|{spec['chanlun_tf']}|{len(chanlun_bars)}|"
        f"{chanlun_bars[0]['timestamp']}|{chanlun_bars[-1]['timestamp']}|"
        f"{chanlun_bars[-1]['close']}"
    )
    digest = hashlib.sha256(sig_src.encode("utf-8")).hexdigest()[:10]
    ds_id = f"mt5-{safe_sym}-{spec['chanlun_tf']}-{digest}"[:90]
    return {
        "id": ds_id,
        "instrument_id": clean_sym,
        "display_name": (display_name or f"{clean_sym} · MT5 实盘")[:60],
        "timeframe": spec["chanlun_tf"],
        "timezone": "UTC",
        "timestamp_semantics": spec["semantics"],
        "adjustment": "none",
        "source": f"OpenOrdersNext MT5 实时已收盘 K 线（{spec['mt5_tf_name']}）",
        "synthetic": False,
        "bars": chanlun_bars,
    }


def summarize_snapshot(
    symbol: str,
    timeframe: str,
    snap: dict[str, Any],
    bars: list[dict[str, Any]],
) -> dict[str, Any]:
    """从 Chanlun-Engine snapshot 提取清晰的结构化缠论研判摘要（供 API / AI 消费）。"""
    spec = normalize_chanlun_timeframe(timeframe)
    last_bar = bars[-1] if bars else {}
    last_close = last_bar.get("close")
    merged = snap.get("merged") or []

    def _bar_time(merged_idx: int) -> str | None:
        if 0 <= merged_idx < len(merged):
            ri = merged[merged_idx].get("ri0")
            if isinstance(ri, int) and 0 <= ri < len(bars):
                return bars[ri]["timestamp"]
        return None

    stroke_records = snap.get("stroke_records") or []
    recent_strokes = []
    for rec in stroke_records[-6:]:
        g = rec.get("geometry") or []
        if len(g) == 5:
            recent_strokes.append({
                "direction": g[4],
                "start_price": g[1],
                "end_price": g[3],
                "start_time": _bar_time(g[0]),
                "end_time": _bar_time(g[2]),
                "status": rec.get("status"),
            })

    seg_records = snap.get("segment_records") or []
    recent_segments = []
    for rec in seg_records[-4:]:
        g = rec.get("segment") or []
        if len(g) == 5:
            recent_segments.append({
                "direction": g[4],
                "start_price": g[1],
                "end_price": g[3],
                "start_time": _bar_time(g[0]),
                "end_time": _bar_time(g[2]),
                "status": rec.get("status"),
            })

    centers = snap.get("centers") or []
    recent_centers = []
    for c in centers[-3:]:
        recent_centers.append({
            "level": c.get("level", 0),
            "zd": c.get("zd"),
            "zg": c.get("zg"),
            "dd": c.get("dd"),
            "gg": c.get("gg"),
            "status": c.get("status"),
            "complete": c.get("complete"),
        })

    price_vs_center = "no_center"
    latest_center = recent_centers[-1] if recent_centers else None
    if latest_center and last_close is not None:
        zg, zd = latest_center.get("zg"), latest_center.get("zd")
        if zg is not None and zd is not None:
            if last_close > zg:
                price_vs_center = "above_zg"
            elif last_close < zd:
                price_vs_center = "below_zd"
            else:
                price_vs_center = "inside_center"

    pa = snap.get("pattern_analysis") or {}
    patterns_out = []
    for p in (pa.get("patterns") or [])[-8:]:
        pt = p.get("point") or {}
        cv = p.get("current_validity") or {}
        patterns_out.append({
            "id": p.get("id"),
            "pattern": p.get("pattern"),
            "side": p.get("side"),
            "level": p.get("level"),
            "status": p.get("status"),
            "price": pt.get("price"),
            "validity": cv.get("status"),
            "known_at": (p.get("known_at") or {}).get("observed_at")
            if isinstance(p.get("known_at"), dict) else p.get("known_at"),
        })

    divergences_out = []
    for div in (pa.get("divergences") or [])[-4:]:
        force = div.get("force") or {}
        divergences_out.append({
            "kind": div.get("kind"),
            "level": div.get("level"),
            "direction": div.get("direction"),
            "status": div.get("status"),
            "ma_weakening": force.get("closed_MA_weakening_observed"),
            "macd_weakening": force.get("auxiliary_weakening_observed"),
        })

    return {
        "symbol": symbol,
        "timeframe": spec["chanlun_tf"],
        "mt5_timeframe": spec["mt5_tf_name"],
        "engine_version": snap.get("engine_version"),
        "structure_scope": snap.get("structure_scope"),
        "as_of": snap.get("as_of"),
        "closed_bar_count": snap.get("closed_bar_count"),
        "last_close": last_close,
        "last_bar_time": last_bar.get("timestamp"),
        "counts": {
            "fractals": len(snap.get("fractals") or []),
            "strokes": len(stroke_records),
            "pending_strokes": len(snap.get("pending_strokes") or []),
            "confirmed_segments": len(snap.get("confirmed_segments") or []),
            "centers": len(centers),
            "patterns": len(pa.get("patterns") or []),
            "divergences": len(pa.get("divergences") or []),
        },
        "latest_center": latest_center,
        "price_vs_center": price_vs_center,
        "recent_strokes": recent_strokes,
        "recent_segments": recent_segments,
        "recent_centers": recent_centers,
        "recent_patterns": patterns_out,
        "recent_divergences": divergences_out,
        "strict_original": False,
        "order_authorized": False,
    }


class EmbeddedChanlun:
    """进程内 Chanlun-Engine 宿主：管理静态资源、SHA-256 校验与原生 Python 会话执行。"""

    MAX_SESSIONS = 16

    def __init__(self) -> None:
        self._lock = threading.Lock()
        self._root: Path | None = None
        self._allowed_paths: set[str] = set()
        self._app_version: str = ""
        self._engine_version: str = ""
        self._adapter: Any = None
        self._session_cls: Any = None
        self._sessions: OrderedDict[str, tuple[threading.Lock, Any]] = OrderedDict()
        self._error: str = ""

    @property
    def is_ready(self) -> bool:
        return self._adapter is not None and self._root is not None

    @property
    def root_dir(self) -> Path | None:
        return self._root

    @property
    def error(self) -> str:
        return self._error

    def status(self) -> dict[str, Any]:
        return {
            "online": self.is_ready,
            "embedded": True,
            "version": self._app_version,
            "engine_version": self._engine_version,
            "error": self._error if not self.is_ready else "",
        }

    def load(self) -> bool:
        """定位、校验全部 21 个核心模块 SHA-256 并导入原生 Python 引擎。可重复调用。"""
        with self._lock:
            if self.is_ready:
                return True
            root = resolve_chanlun_dir()
            if root is None:
                self._error = (
                    "未找到内嵌 Chanlun-Engine 资源目录（chanlun_engine/engine/product_adapter.py），"
                    "请检查打包产物或设置 OPENORDERS_CHANLUN_DIR"
                )
                return False

            engine_dir = root / "engine"
            manifest_path = engine_dir / "manifest.json"
            asset_manifest_path = root / "asset-manifest.json"
            try:
                engine_manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
                runtime_files = engine_manifest.get("runtime_files") or []
                if not runtime_files:
                    raise RuntimeError("engine/manifest.json 缺少 runtime_files")
                for row in runtime_files:
                    mod_file = engine_dir / row["name"]
                    if not mod_file.is_file():
                        raise RuntimeError(f"缺少缠论核心模块: {row['name']}")
                    raw_bytes = mod_file.read_bytes()
                    digest = hashlib.sha256(raw_bytes).hexdigest()
                    if digest != row["sha256"]:
                        lf_digest = hashlib.sha256(
                            raw_bytes.replace(b"\r\n", b"\n")
                        ).hexdigest()
                        if lf_digest != row["sha256"]:
                            raise RuntimeError(f"缠论核心模块校验和不一致: {row['name']}")

                asset_manifest = json.loads(asset_manifest_path.read_text(encoding="utf-8"))
                allowed = {row["path"] for row in asset_manifest.get("files", [])}
                allowed.add("asset-manifest.json")

                engine_str = str(engine_dir)
                if engine_str not in sys.path:
                    sys.path.insert(0, engine_str)
                adapter = importlib.import_module("product_adapter")
                session_mod = importlib.import_module("engine_session")

                self._root = root
                self._allowed_paths = allowed
                self._app_version = str(asset_manifest.get("version") or "0.30.4")
                self._engine_version = str(engine_manifest.get("engine_version") or "local-0.21.1")
                self._adapter = adapter
                self._session_cls = session_mod.EngineSession
                self._error = ""
                return True
            except Exception as exc:
                self._error = f"加载内嵌 Chanlun-Engine 失败: {exc}"
                return False

    def _require(self) -> tuple[Any, Any]:
        if not self.is_ready and not self.load():
            raise RuntimeError(self._error or "内嵌 Chanlun-Engine 未就绪")
        return self._adapter, self._session_cls

    def _get_session(self, session_id: str) -> tuple[threading.Lock, Any]:
        _, session_cls = self._require()
        sid = (session_id or "default").strip()[:96] or "default"
        with self._lock:
            pair = self._sessions.get(sid)
            if pair is not None:
                self._sessions.move_to_end(sid)
                return pair
            pair = (threading.Lock(), session_cls())
            self._sessions[sid] = pair
            while len(self._sessions) > self.MAX_SESSIONS:
                self._sessions.popitem(last=False)
            return pair

    # ---------------- 原生 Python 引擎执行 ----------------

    def execute_request(self, request_text: str, session_id: str = "default") -> dict[str, Any]:
        """执行 Chanlun-Engine 完整 JSON 协议（7 类 action），增量会话按 session_id 隔离。"""
        adapter, _ = self._require()
        try:
            req = adapter._validated_request(request_text)
        except Exception as exc:
            raise ValueError(_friendly_engine_error(exc)) from exc

        action = req["action"]
        try:
            if action in ("incremental_snapshot", "session_ledger", "reset_session"):
                sess_lock, session = self._get_session(session_id)
                with sess_lock:
                    if action == "session_ledger":
                        raw_out = session.export()
                        return {"ok": True, "result": raw_out}
                    if action == "reset_session":
                        raw_out = session.reset()
                        return {"ok": True, "result": raw_out}
                    raw_out = session.observe(req["payload"])
                    return {
                        "ok": True,
                        "result": raw_out["snapshot"],
                        "audit": raw_out["audit"],
                    }

            if action == "snapshot":
                out = adapter.snapshot(req["payload"])
            elif action == "trace":
                out = adapter.first_observation(req)
            elif action == "trace_pattern":
                out = adapter.first_pattern_observation(req)
            elif action == "compare_strokes":
                out = adapter.compare_strokes(req["payload"], req["geometries"])
            else:
                raise ValueError(f"不支持的动作: {action}")
            return {"ok": True, "result": out}
        except Exception as exc:
            raise ValueError(_friendly_engine_error(exc)) from exc

    def stream_pattern_trace(self, request_text: str) -> Iterator[str]:
        """流式执行 trace_pattern，逐行产出 NDJSON 进度与最终结果事件。"""
        adapter, _ = self._require()
        try:
            for line in adapter.pattern_trace_json(request_text):
                yield line + "\n"
        except Exception as exc:
            yield (
                json.dumps(
                    {"type": "error", "message": _friendly_engine_error(exc)},
                    ensure_ascii=False,
                )
                + "\n"
            )

    def analyze_mt5_bars(
        self,
        symbol: str,
        timeframe: str,
        bars: list[dict[str, Any]],
        center_level: int = 0,
    ) -> dict[str, Any]:
        """对 MT5 已收盘 K 线执行一次无状态缠论结构计算并返回摘要。"""
        adapter, _ = self._require()
        ds = build_mt5_dataset(symbol, timeframe, bars)
        payload: dict[str, Any] = {
            "meta": {
                "instrument_id": ds["instrument_id"],
                "timeframe": ds["timeframe"],
                "timestamp_semantics": ds["timestamp_semantics"],
                "adjustment": ds["adjustment"],
                "timezone": ds["timezone"],
            },
            "bars": ds["bars"],
            "structure_scope": "primary_model",
            "center_level": max(0, min(8, int(center_level))),
        }
        steps = adapter.observation_steps(payload)
        if not steps:
            raise ValueError("当前 K 线不足以构成有效已收盘观察点")
        payload["as_of"] = steps[-1]["as_of"]
        snap = adapter.snapshot(payload)
        return summarize_snapshot(ds["instrument_id"], ds["timeframe"], snap, ds["bars"])

    # ---------------- 静态资源托管与桥接注入 ----------------

    def virtual_script(self, rel_path: str) -> tuple[bytes, str] | None:
        """返回由 OpenOrders 注入的同源桥接脚本。"""
        clean = rel_path.lstrip("/")
        if clean == "openorders-engine-client.js":
            return (
                _OPENORDERS_ENGINE_CLIENT_JS.encode("utf-8"),
                "application/javascript; charset=utf-8",
            )
        if clean == "openorders-bridge.js":
            return (
                _OPENORDERS_BRIDGE_JS.encode("utf-8"),
                "application/javascript; charset=utf-8",
            )
        return None

    def patch_index_html(self, raw_bytes: bytes) -> bytes:
        """对 index.html 做最小化同源补丁：去掉 Pyodide 预加载、接入原生引擎与 MT5 桥接。"""
        html = raw_bytes.decode("utf-8")
        # 1. 移除 Pyodide WASM 预加载标签（已改为 FastAPI 原生 Python 执行）
        html = re.sub(
            r'<link\s+rel="(?:preload|modulepreload)"\s+href="vendor/pyodide/[^"]*"[^>]*>\s*',
            "",
            html,
        )
        # 2. 替换 engine-client.js 为原生 FastAPI 客户端
        html = re.sub(
            r'src="app/engine-client\.js(?:\?[^"]*)?"',
            f'src="openorders-engine-client.js?v={self._app_version or "0.30.4"}"',
            html,
            count=1,
        )
        # 3. 尾部注入同源桥接脚本（遵守 CSP script-src 'self'）
        bridge_tag = (
            f'<script defer src="openorders-bridge.js?v={self._app_version or "0.30.4"}"></script>'
        )
        if "openorders-bridge.js" not in html:
            if "</body>" in html:
                html = html.replace("</body>", bridge_tag + "\n</body>", 1)
            else:
                html += "\n" + bridge_tag
        return html.encode("utf-8")

    def static_file(self, rel_path: str) -> tuple[Path, str] | None:
        """按 asset-manifest.json 白名单解析静态文件路径与 MIME 类型。"""
        if not self.is_ready and not self.load():
            return None
        assert self._root is not None
        norm = rel_path.lstrip("/") or "index.html"
        if norm not in self._allowed_paths:
            return None
        candidate = (self._root / norm).resolve()
        try:
            candidate.relative_to(self._root)
        except ValueError:
            return None
        if not candidate.is_file() or candidate.is_symlink():
            return None
        suffix = candidate.suffix.lower()
        ctype = _MIME_OVERRIDES.get(suffix)
        if not ctype:
            guessed, _ = mimetypes.guess_type(str(candidate))
            ctype = guessed or "application/octet-stream"
        return candidate, ctype
