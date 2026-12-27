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

# 注入给 /chanlun-app/index.html 的同源原生引擎客户端（含非 HTTPS HTTP 环境 Web Crypto SHA-256/randomUUID 兜底，替代 Pyodide Worker）
_OPENORDERS_ENGINE_CLIENT_JS = r"""(function(){
  'use strict';

  // ---------------- 非安全上下文（如局域网 http://IP:8899）Web Crypto 兼容兜底 ----------------
  // 浏览器仅在 HTTPS 或 localhost 下暴露 crypto.subtle / crypto.randomUUID；
  // 上游 terminal.js 与 structure-input.js 依赖 crypto.subtle.digest('SHA-256', ...) 与 crypto.randomUUID()。
  (function installCryptoPolyfill() {
    const SHA256_K = new Uint32Array([
      0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
      0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
      0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
      0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
      0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
      0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
      0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
      0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2,
    ]);

    function rotr(x, n) {
      return (x >>> n) | (x << (32 - n));
    }

    function sha256Bytes(input) {
      let bytes;
      if (input instanceof ArrayBuffer) {
        bytes = new Uint8Array(input);
      } else if (ArrayBuffer.isView(input)) {
        bytes = new Uint8Array(input.buffer, input.byteOffset, input.byteLength);
      } else {
        throw new TypeError('digest data must be an ArrayBuffer or ArrayBufferView');
      }

      const len = bytes.length;
      const bitLen = len * 8;
      const paddedLen = ((len + 9 + 63) & ~63);
      const padded = new Uint8Array(paddedLen);
      padded.set(bytes, 0);
      padded[len] = 0x80;
      const view = new DataView(padded.buffer);
      view.setUint32(paddedLen - 8, Math.floor(bitLen / 0x100000000), false);
      view.setUint32(paddedLen - 4, bitLen >>> 0, false);

      let h0 = 0x6a09e667, h1 = 0xbb67ae85, h2 = 0x3c6ef372, h3 = 0xa54ff53a;
      let h4 = 0x510e527f, h5 = 0x9b05688c, h6 = 0x1f83d9ab, h7 = 0x5be0cd19;
      const w = new Uint32Array(64);

      for (let off = 0; off < paddedLen; off += 64) {
        for (let i = 0; i < 16; i++) {
          w[i] = view.getUint32(off + i * 4, false);
        }
        for (let i = 16; i < 64; i++) {
          const s0 = rotr(w[i - 15], 7) ^ rotr(w[i - 15], 18) ^ (w[i - 15] >>> 3);
          const s1 = rotr(w[i - 2], 17) ^ rotr(w[i - 2], 19) ^ (w[i - 2] >>> 10);
          w[i] = (w[i - 16] + s0 + w[i - 7] + s1) >>> 0;
        }
        let a = h0, b = h1, c = h2, d = h3, e = h4, f = h5, g = h6, h = h7;
        for (let i = 0; i < 64; i++) {
          const S1 = rotr(e, 6) ^ rotr(e, 11) ^ rotr(e, 25);
          const ch = (e & f) ^ (~e & g);
          const temp1 = (h + S1 + ch + SHA256_K[i] + w[i]) >>> 0;
          const S0 = rotr(a, 2) ^ rotr(a, 13) ^ rotr(a, 22);
          const maj = (a & b) ^ (a & c) ^ (b & c);
          const temp2 = (S0 + maj) >>> 0;
          h = g; g = f; f = e; e = (d + temp1) >>> 0;
          d = c; c = b; b = a; a = (temp1 + temp2) >>> 0;
        }
        h0 = (h0 + a) >>> 0; h1 = (h1 + b) >>> 0; h2 = (h2 + c) >>> 0; h3 = (h3 + d) >>> 0;
        h4 = (h4 + e) >>> 0; h5 = (h5 + f) >>> 0; h6 = (h6 + g) >>> 0; h7 = (h7 + h) >>> 0;
      }

      const out = new ArrayBuffer(32);
      const outView = new DataView(out);
      outView.setUint32(0, h0, false); outView.setUint32(4, h1, false);
      outView.setUint32(8, h2, false); outView.setUint32(12, h3, false);
      outView.setUint32(16, h4, false); outView.setUint32(20, h5, false);
      outView.setUint32(24, h6, false); outView.setUint32(28, h7, false);
      return out;
    }

    async function fallbackDigest(algorithm, data) {
      const name = String(typeof algorithm === 'string' ? algorithm : algorithm?.name || '').toUpperCase();
      if (name !== 'SHA-256') {
        throw new Error('OpenOrders HTTP 兜底仅支持 SHA-256，收到: ' + name);
      }
      return sha256Bytes(data);
    }

    function fallbackRandomUUID() {
      const buf = new Uint8Array(16);
      if (typeof globalThis.crypto?.getRandomValues === 'function') {
        globalThis.crypto.getRandomValues(buf);
      } else {
        for (let i = 0; i < 16; i++) buf[i] = Math.floor(Math.random() * 256);
      }
      buf[6] = (buf[6] & 0x0f) | 0x40;
      buf[8] = (buf[8] & 0x3f) | 0x80;
      const hex = Array.from(buf, (b) => b.toString(16).padStart(2, '0')).join('');
      return hex.slice(0, 8) + '-' + hex.slice(8, 12) + '-' + hex.slice(12, 16) + '-' + hex.slice(16, 20) + '-' + hex.slice(20);
    }

    const c = globalThis.crypto;
    if (!c) {
      try {
        Object.defineProperty(globalThis, 'crypto', {
          value: {subtle: {digest: fallbackDigest}, randomUUID: fallbackRandomUUID},
          configurable: true,
        });
      } catch {}
      return;
    }

    if (typeof c.randomUUID !== 'function') {
      try {
        Object.defineProperty(c, 'randomUUID', {value: fallbackRandomUUID, configurable: true});
      } catch {
        try {
          Object.defineProperty(Object.getPrototypeOf(c), 'randomUUID', {value: fallbackRandomUUID, configurable: true});
        } catch {}
      }
    }

    if (!c.subtle || typeof c.subtle.digest !== 'function') {
      const subtlePolyfill = {digest: fallbackDigest};
      try {
        Object.defineProperty(c, 'subtle', {value: subtlePolyfill, configurable: true});
      } catch {
        try {
          Object.defineProperty(Object.getPrototypeOf(c), 'subtle', {
            get: () => subtlePolyfill,
            configurable: true,
          });
        } catch {}
      }
    }
  })();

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

# 注入给 /chanlun-app/index.html 的 MT5 适配样式（品种下拉搜索框 + 分类/周期扩展）
_OPENORDERS_MT5_CSS = r"""
/* OpenOrdersNext MT5 缠论分析适配样式（沿用上游主题变量） */
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-analysis-heading {
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-badge {
  display: inline-flex;
  align-items: center;
  padding: 3px 9px;
  border: 1px solid var(--product-line);
  border-radius: 999px;
  background: var(--product-panel-alt);
  color: var(--product-blue);
  font-size: 11px;
  font-weight: 600;
  letter-spacing: .02em;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-field-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-field-meta {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  font-size: 12px;
  color: var(--product-muted);
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-link-btn {
  padding: 2px 6px;
  border: 1px solid var(--product-line);
  border-radius: 7px;
  background: transparent;
  color: var(--product-muted);
  font-size: 11px;
  line-height: 1.4;
  cursor: pointer;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-link-btn:hover {
  color: var(--product-text);
  border-color: var(--product-blue);
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-combobox-wrap {
  position: relative;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-combobox {
  position: relative;
  display: flex;
  align-items: center;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-combobox input {
  width: 100%;
  min-width: 0;
  min-height: 48px;
  padding: 11px 74px 11px 14px;
  border: 1px solid var(--product-line);
  border-radius: 12px;
  color: var(--product-text);
  background: var(--product-bg);
  font: inherit;
  font-size: 15px;
  outline: none;
  transition: border-color .15s, box-shadow .15s;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-combobox input:focus {
  border-color: var(--product-blue);
  box-shadow: 0 0 0 2px color-mix(in srgb, var(--product-blue) 18%, transparent);
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-combobox-controls {
  position: absolute;
  right: 8px;
  top: 50%;
  transform: translateY(-50%);
  display: inline-flex;
  align-items: center;
  gap: 2px;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-combo-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 30px;
  height: 30px;
  padding: 0;
  border: 0;
  border-radius: 8px;
  background: transparent;
  color: var(--product-muted);
  font-size: 14px;
  line-height: 1;
  cursor: pointer;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-combo-btn:hover {
  color: var(--product-text);
  background: var(--product-panel-alt);
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-combo-btn[hidden] {
  display: none !important;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-combo-chevron svg {
  width: 16px;
  height: 16px;
  fill: none;
  stroke: currentColor;
  stroke-width: 2;
  stroke-linecap: round;
  stroke-linejoin: round;
  transition: transform .15s;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-combobox-wrap.is-open .mt5-combo-chevron svg {
  transform: rotate(180deg);
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-dropdown {
  position: absolute;
  left: 0;
  right: 0;
  top: calc(100% + 6px);
  z-index: 40;
  display: flex;
  flex-direction: column;
  max-height: 310px;
  border: 1px solid var(--product-line);
  border-radius: 12px;
  background: var(--product-panel);
  box-shadow: 0 12px 28px rgba(0, 0, 0, .18);
  overflow: hidden;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-dropdown[hidden] {
  display: none !important;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-dropdown-head {
  padding: 7px 12px;
  border-bottom: 1px solid var(--product-line);
  background: var(--product-panel-alt);
  color: var(--product-muted);
  font-size: 11px;
  display: flex;
  justify-content: space-between;
  gap: 8px;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-dropdown-list {
  overflow-y: auto;
  display: flex;
  flex-direction: column;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-dropdown-option {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  min-height: 44px;
  padding: 9px 13px;
  border: 0;
  border-bottom: 1px solid var(--product-line);
  background: transparent;
  color: var(--product-text);
  text-align: left;
  cursor: pointer;
  font: inherit;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-dropdown-option:last-child {
  border-bottom: 0;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-dropdown-option:hover,
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-dropdown-option[aria-selected="true"] {
  background: var(--product-panel-alt);
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-opt-main {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  min-width: 0;
  flex-wrap: wrap;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-opt-main strong {
  font-size: 14px;
  font-weight: 600;
  color: var(--product-text);
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-opt-tag {
  padding: 1px 6px;
  border-radius: 6px;
  font-size: 10px;
  font-weight: 600;
  border: 1px solid var(--product-line);
  color: var(--product-muted);
  background: var(--product-bg);
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-opt-tag.is-fav {
  color: var(--product-blue);
  border-color: color-mix(in srgb, var(--product-blue) 45%, var(--product-line));
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-opt-tag.is-loaded {
  color: var(--product-green, #16a34a);
  border-color: color-mix(in srgb, var(--product-green, #16a34a) 40%, var(--product-line));
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-opt-desc {
  font-size: 12px;
  color: var(--product-muted);
  text-align: right;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  max-width: 55%;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-dropdown-empty {
  padding: 16px 14px;
  color: var(--product-muted);
  font-size: 12px;
  text-align: center;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-fetch-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 12px;
  margin: 0 0 20px;
  padding: 10px 13px;
  border: 1px solid var(--product-line);
  border-radius: 12px;
  background: var(--product-bg);
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-count-field {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  color: var(--product-muted);
  font-size: 13px;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-count-field select {
  min-height: 34px;
  padding: 4px 10px;
  border: 1px solid var(--product-line);
  border-radius: 8px;
  background: var(--product-panel);
  color: var(--product-text);
  font: inherit;
  font-size: 13px;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-multi-toggle {
  display: inline-flex;
  align-items: center;
  gap: 7px;
  color: var(--product-text);
  font-size: 13px;
  cursor: pointer;
  user-select: none;
}
body.terminal-app.chan-product-mode.chan-native-navigation .mt5-multi-toggle input {
  width: 16px;
  height: 16px;
  accent-color: var(--product-blue);
  cursor: pointer;
}
body.terminal-app.chan-product-mode.chan-native-navigation #mt5AnalysisSubmit {
  width: 100%;
  min-height: 48px;
  border-radius: 12px;
  font-size: 16px;
  font-weight: 600;
}
body.terminal-app.chan-product-mode.chan-native-navigation #mt5AnalysisLoaded {
  display: flex;
  flex-wrap: wrap;
  gap: 9px;
  margin-top: 13px;
}
body.terminal-app.chan-product-mode.chan-native-navigation #mt5AnalysisLoaded > button {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 3px;
  min-height: 48px;
  padding: 10px 14px;
  border: 1px solid var(--product-line);
  border-radius: 12px;
  color: var(--product-text);
  background: var(--product-panel);
  font-size: 13px;
  cursor: pointer;
}
body.terminal-app.chan-product-mode.chan-native-navigation #mt5AnalysisLoaded > button:hover {
  border-color: var(--product-blue);
}
body.terminal-app.chan-product-mode.chan-native-navigation #mt5AnalysisLoaded > button.is-mt5 {
  border-color: color-mix(in srgb, var(--product-blue) 45%, var(--product-line));
}
body.terminal-app.chan-product-mode.chan-native-navigation #mt5AnalysisLoaded small {
  font-size: 10px;
  color: var(--product-muted);
}
@media (max-width: 760px) {
  body.terminal-app.chan-product-mode.chan-native-navigation .mt5-opt-desc {
    max-width: 46%;
  }
}

/* ---------------- K 线图悬浮缩放工具条（桌面 / 移动端 / chan-desk 统一可见） ---------------- */
#chartStage {
  position: relative;
}
.oo-zoom-bar {
  position: absolute;
  left: 50%;
  bottom: 12px;
  transform: translateX(-50%);
  z-index: 18;
  display: inline-flex;
  align-items: center;
  gap: 4px;
  max-width: calc(100% - 20px);
  padding: 4px 8px;
  border: 1px solid var(--desk-line, var(--product-line, rgba(128, 128, 128, .28)));
  border-radius: 999px;
  background: color-mix(in srgb, var(--desk-surface, var(--product-panel, #ffffff)) 88%, transparent);
  backdrop-filter: blur(8px);
  -webkit-backdrop-filter: blur(8px);
  box-shadow: 0 4px 16px rgba(0, 0, 0, .14);
  color: var(--desk-text, var(--product-text, #1f2937));
  font-size: 12px;
  line-height: 1;
  user-select: none;
  opacity: .84;
  transition: opacity .16s ease, box-shadow .16s ease;
}
.oo-zoom-bar:hover,
.oo-zoom-bar:focus-within {
  opacity: 1;
  box-shadow: 0 6px 20px rgba(0, 0, 0, .2);
}
.oo-zoom-bar[hidden] {
  display: none !important;
}
#chartStage.is-loading .oo-zoom-bar {
  opacity: 0;
  pointer-events: none;
}
.oo-zoom-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-width: 26px;
  height: 26px;
  padding: 0 6px;
  border: 0;
  border-radius: 999px;
  background: transparent;
  color: inherit;
  font: inherit;
  font-weight: 600;
  cursor: pointer;
  white-space: nowrap;
}
.oo-zoom-btn:hover {
  background: var(--product-panel-alt, rgba(128, 128, 128, .16));
  color: var(--desk-accent, var(--product-blue, #2563eb));
}
.oo-zoom-btn:active {
  transform: scale(.95);
}
.oo-zoom-btn.is-preset {
  font-size: 11px;
  font-weight: 500;
  padding: 0 7px;
  color: var(--desk-muted, var(--product-muted, #6b7280));
}
.oo-zoom-btn.is-preset:hover,
.oo-zoom-btn.is-preset.is-active {
  color: var(--desk-accent, var(--product-blue, #2563eb));
  background: var(--product-panel-alt, rgba(128, 128, 128, .16));
}
.oo-zoom-sep {
  width: 1px;
  height: 14px;
  margin: 0 2px;
  background: var(--desk-line, var(--product-line, rgba(128, 128, 128, .28)));
  flex: none;
}
.oo-zoom-slider {
  width: 82px;
  height: 4px;
  margin: 0 3px;
  accent-color: var(--desk-accent, var(--product-blue, #2563eb));
  cursor: pointer;
}
.oo-zoom-info {
  padding: 0 5px;
  font-size: 11px;
  font-variant-numeric: tabular-nums;
  color: var(--desk-muted, var(--product-muted, #6b7280));
  white-space: nowrap;
}
@media (max-width: 760px) {
  .oo-zoom-bar {
    bottom: 8px;
    padding: 3px 6px;
    gap: 2px;
  }
  .oo-zoom-slider,
  .oo-zoom-info,
  .oo-zoom-btn.is-pan {
    display: none;
  }
}
"""

# 注入给 /chanlun-app/index.html 的 MT5 行情目录与加载适配器（在 chan-product-runtime.js 之前加载，注册 window.ChanMarket）
_OPENORDERS_MT5_MARKET_JS = r"""(function(){
  'use strict';

  const DEFAULT_SYMBOLS = [
    'XAUUSD', 'XAGUSD', 'EURUSD', 'GBPUSD', 'USDJPY', 'USDCHF',
    'AUDUSD', 'USDCAD', 'NZDUSD', 'EURGBP', 'GBPJPY', 'EURJPY',
    'US30', 'NAS100', 'SPX500', 'USOIL', 'UKOIL', 'BTCUSD', 'ETHUSD',
  ];

  // 中文常用名称 -> MT5 品种代码关键词别名，便于中文/英文混合搜索
  const CN_ALIASES = [
    ['黄金', ['XAU', 'GOLD']],
    ['白银', ['XAG', 'SILVER']],
    ['原油', ['OIL', 'WTI', 'BRENT', 'XTI', 'XBR']],
    ['美油', ['USOIL', 'WTI', 'XTI']],
    ['布油', ['UKOIL', 'BRENT', 'XBR']],
    ['比特币', ['BTC']],
    ['以太坊', ['ETH']],
    ['欧元', ['EUR']],
    ['英镑', ['GBP']],
    ['日元', ['JPY']],
    ['澳元', ['AUD']],
    ['加元', ['CAD']],
    ['瑞郎', ['CHF']],
    ['纽元', ['NZD']],
    ['美元', ['USD', 'DXY']],
    ['道指', ['US30', 'DJ30', 'WS30']],
    ['纳指', ['NAS100', 'USTEC', 'NDX']],
    ['标普', ['SPX500', 'US500']],
    ['恒指', ['HK50', 'HSI']],
    ['德指', ['DE40', 'DAX', 'GER']],
  ];

  const DEFAULT_SET = new Set(DEFAULT_SYMBOLS);
  const TF_LABELS = {
    '30m': 'M30 · 30分钟',
    '60m': 'H1 · 60分钟',
    '1d': 'D1 · 日线',
    '1w': 'W1 · 周线',
  };

  const state = {
    loaded: false,
    loading: null,
    degraded: false,
    error: '',
    symbols: [],      // [{symbol, name, description, path, category, favorite, isDefault}]
    categories: [],   // [{name, count}]
    favorites: new Set(),
    byUpper: new Map(),
  };

  function postParent(payload) {
    if (window.parent && window.parent !== window) {
      window.parent.postMessage(payload, window.location.origin);
    }
  }

  function categoryOf(pathStr) {
    const raw = String(pathStr || '').trim();
    if (!raw) return '其他';
    return raw.split('\\')[0] || '其他';
  }

  function buildCatalog(rawSymbols, rawFavorites, degraded, errMsg) {
    const favSet = new Set(
      (Array.isArray(rawFavorites) ? rawFavorites : [])
        .map((s) => String(s || '').trim().toUpperCase())
        .filter(Boolean)
    );
    const items = [];
    const seen = new Set();
    const catCount = new Map();

    const rows = Array.isArray(rawSymbols) ? rawSymbols : [];
    for (const row of rows) {
      const sym = String(row?.name || '').trim();
      if (!sym) continue;
      const upper = sym.toUpperCase();
      if (seen.has(upper)) continue;
      seen.add(upper);
      const cat = categoryOf(row?.path);
      const baseCode = upper.replace(/[a-z]+$/i, '');
      const isFav = favSet.has(upper) || favSet.has(baseCode);
      const isDef = DEFAULT_SET.has(upper) || DEFAULT_SET.has(baseCode) || DEFAULT_SYMBOLS.some((d) => upper.startsWith(d) && upper.length <= d.length + 2);
      const desc = String(row?.description || '').trim();
      items.push({
        symbol: sym,
        name: sym,
        description: desc,
        path: String(row?.path || ''),
        category: cat,
        favorite: isFav,
        isDefault: isDef,
        searchText: (sym + ' ' + desc + ' ' + cat + ' ' + String(row?.path || '')).toLowerCase(),
      });
      catCount.set(cat, (catCount.get(cat) || 0) + 1);
    }

    // 若终端目录为空或拉取失败，用常用 MT5 品种列表兜底
    if (!items.length) {
      for (const sym of DEFAULT_SYMBOLS) {
        const upper = sym.toUpperCase();
        seen.add(upper);
        items.push({
          symbol: sym,
          name: sym,
          description: 'MT5 常用交易品种',
          path: 'MT5',
          category: '常用',
          favorite: favSet.has(upper),
          isDefault: true,
          searchText: (sym + ' mt5 常用').toLowerCase(),
        });
      }
      catCount.set('常用', items.length);
    } else {
      // 保留收藏但未出现在目录中的自定义品种
      for (const fav of favSet) {
        if (seen.has(fav)) continue;
        seen.add(fav);
        items.push({
          symbol: fav,
          name: fav,
          description: '自选收藏品种',
          path: 'Favorites',
          category: '收藏',
          favorite: true,
          isDefault: DEFAULT_SET.has(fav),
          searchText: (fav + ' 收藏').toLowerCase(),
        });
        catCount.set('收藏', (catCount.get('收藏') || 0) + 1);
      }
    }

    // 排序：收藏 > 默认常用（保持 DEFAULT_SYMBOLS 顺位）> 字母序
    const defaultRank = (sym) => {
      const u = sym.toUpperCase();
      const idx = DEFAULT_SYMBOLS.findIndex((d) => u === d || (u.startsWith(d) && u.length <= d.length + 2));
      return idx >= 0 ? idx : 9999;
    };
    items.sort((a, b) => {
      if (a.favorite !== b.favorite) return a.favorite ? -1 : 1;
      if (a.isDefault !== b.isDefault) return a.isDefault ? -1 : 1;
      const ra = defaultRank(a.symbol), rb = defaultRank(b.symbol);
      if (ra !== rb) return ra - rb;
      return a.symbol.localeCompare(b.symbol);
    });

    state.symbols = items;
    state.favorites = favSet;
    state.categories = [...catCount.entries()]
      .sort((a, b) => a[0].localeCompare(b[0]))
      .map(([name, count]) => ({name, count}));
    state.byUpper = new Map(items.map((it) => [it.symbol.toUpperCase(), it]));
    state.loaded = true;
    state.degraded = Boolean(degraded);
    state.error = errMsg || '';
    return state;
  }

  async function loadCatalog(force = false) {
    if (state.loaded && !force) return state;
    if (state.loading && !force) return state.loading;
    const task = (async () => {
      try {
        const [symResp, favResp] = await Promise.all([
          fetch('/api/market/symbols', {credentials: 'same-origin', cache: 'no-store'}),
          fetch('/api/market/favorites', {credentials: 'same-origin', cache: 'no-store'}).catch(() => null),
        ]);
        let symData = null;
        if (symResp.ok) {
          symData = await symResp.json().catch(() => null);
        }
        let favData = [];
        if (favResp && favResp.ok) {
          favData = await favResp.json().catch(() => []);
        }
        if (symData && Array.isArray(symData.symbols) && symData.symbols.length > 0) {
          return buildCatalog(symData.symbols, favData, false, '');
        }
        const errText = symResp.ok ? 'MT5 品种目录为空' : ('MT5 目录暂不可用 (HTTP ' + symResp.status + ')');
        return buildCatalog([], favData, true, errText);
      } catch (err) {
        return buildCatalog([], [], true, (err && err.message) || 'MT5 目录读取失败');
      } finally {
        if (state.loading === task) state.loading = null;
      }
    })();
    state.loading = task;
    return task;
  }

  function expandQueryTokens(q) {
    const raw = String(q || '').trim().toLowerCase();
    if (!raw) return [];
    const tokens = [raw];
    for (const [cn, aliases] of CN_ALIASES) {
      if (raw.includes(cn)) {
        for (const a of aliases) tokens.push(a.toLowerCase());
      }
    }
    return [...new Set(tokens)];
  }

  function scoreItem(item, rawLower, tokens, loadedSet) {
    if (!rawLower) {
      let score = 0;
      if (loadedSet.has(item.symbol.toUpperCase())) score += 40;
      if (item.favorite) score += 30;
      if (item.isDefault) score += 20;
      return score;
    }
    const symLower = item.symbol.toLowerCase();
    if (symLower === rawLower) return 1000;
    if (symLower.startsWith(rawLower)) return 800;
    if (symLower.includes(rawLower)) return 600;
    for (const tok of tokens) {
      if (tok === rawLower) continue;
      if (symLower.startsWith(tok)) return 520;
      if (symLower.includes(tok)) return 460;
    }
    if (item.searchText.includes(rawLower)) return 320;
    for (const tok of tokens) {
      if (item.searchText.includes(tok)) return 260;
    }
    return -1;
  }

  function loadedSymbolSet() {
    const set = new Set();
    try {
      const ctx = window.ChanWorkbench?.context?.();
      for (const d of ctx?.datasets || []) {
        if (d && !d.synthetic && typeof d.instrument_id === 'string') {
          set.add(d.instrument_id.toUpperCase());
        }
      }
    } catch {}
    return set;
  }

  async function search(query, {signal, category = '', limit = 80} = {}) {
    if (signal?.aborted) {
      throw Object.assign(new Error('搜索已取消。'), {name: 'AbortError'});
    }
    await loadCatalog(false);
    if (signal?.aborted) {
      throw Object.assign(new Error('搜索已取消。'), {name: 'AbortError'});
    }
    const raw = String(query || '').trim();
    const rawLower = raw.toLowerCase();
    const tokens = expandQueryTokens(raw);
    const loadedSet = loadedSymbolSet();

    let pool = state.symbols;
    if (category === '__featured__') {
      const featured = pool.filter((it) => it.favorite || it.isDefault || loadedSet.has(it.symbol.toUpperCase()));
      if (featured.length) pool = featured;
    } else if (category) {
      pool = pool.filter((it) => it.category === category);
    }

    const scored = [];
    for (const item of pool) {
      const s = scoreItem(item, rawLower, tokens, loadedSet);
      if (s < 0) continue;
      scored.push({item, score: s});
    }
    scored.sort((a, b) => (b.score - a.score) || a.item.symbol.localeCompare(b.item.symbol));

    const stocks = scored.slice(0, limit).map(({item}) => ({
      symbol: item.symbol,
      name: item.description ? (item.symbol + ' · ' + item.description) : item.symbol,
      shortName: item.symbol,
      description: item.description,
      category: item.category,
      favorite: item.favorite,
      isDefault: item.isDefault,
      loaded: loadedSet.has(item.symbol.toUpperCase()),
    }));

    const total = pool.length;
    const msg = state.degraded
      ? 'MT5 常用列表（共 ' + stocks.length + ' 项，可手输任意品种）'
      : raw
        ? ('MT5 品种匹配 ' + scored.length + ' 项（目录共 ' + total + ' 项）')
        : ('MT5 品种目录（显示 ' + stocks.length + ' / ' + total + ' 项）');
    return {stocks, total: scored.length, catalogTotal: total, degraded: state.degraded, message: msg};
  }

  async function load(symbol, period = '60m', options = {}) {
    const cleanSym = String(symbol || '').trim();
    if (!cleanSym) throw new Error('请选择或输入 MT5 品种。');
    const tf = ['30m', '60m', '1d', '1w'].includes(period) ? period : '60m';
    const count = Math.max(50, Math.min(5000, Number(options.count) || 500));
    // chan-product-runtime 的 loadSelectedStock 在非 30m 时要求 sources 包含同来源 30m 上下文
    const multi = options.multi !== undefined ? Boolean(options.multi) : (tf !== '30m');
    const params = new URLSearchParams({
      symbol: cleanSym,
      timeframe: tf,
      count: String(count),
      multi: multi ? 'true' : 'false',
    });
    const resp = await fetch('/api/chanlun/mt5/dataset?' + params.toString(), {
      credentials: 'same-origin',
      cache: 'no-store',
      signal: options.signal,
    });
    const data = await resp.json().catch(() => null);
    if (!resp.ok || !data || !data.dataset) {
      const detail = (data && (data.detail || data.error)) || ('读取 MT5 行情失败 (HTTP ' + resp.status + ')');
      throw new Error(detail);
    }

    const dataset = data.dataset;
    const sources = Array.isArray(data.sources) ? data.sources : [];
    const preserveRequestedId = options.preserveRequestedId !== false;
    // 若调用方来自 chan-product-runtime（校验 dataset.instrument_id === wanted.symbol），
    // 且经纪商自动补齐了后缀（如 XAUUSD -> XAUUSDm），统一对齐 instrument_id 防止误报不匹配。
    if (preserveRequestedId && dataset.instrument_id !== cleanSym) {
      dataset.instrument_id = cleanSym;
      for (const s of sources) {
        if (s && typeof s === 'object') s.instrument_id = cleanSym;
      }
    }

    postParent({
      type: 'openorders:mt5-loaded',
      symbol: data.symbol || dataset.instrument_id,
      timeframe: dataset.timeframe || tf,
      bars: Array.isArray(dataset.bars) ? dataset.bars.length : (data.bars || 0),
      extraCount: sources.length,
      warnings: Array.isArray(data.warnings) ? data.warnings : [],
    });

    return {
      dataset,
      sources,
      resolvedSymbol: data.symbol || dataset.instrument_id,
      warnings: Array.isArray(data.warnings) ? data.warnings : [],
      bars: Array.isArray(dataset.bars) ? dataset.bars.length : (data.bars || 0),
    };
  }

  window.ChanMarket = {
    provider: 'mt5',
    DEFAULT_SYMBOLS,
    TF_LABELS,
    loadCatalog,
    getState: () => state,
    search,
    load,
  };

  // 页面启动时后台预热 MT5 品种目录
  void loadCatalog(false);
})();
"""

# 注入给 /chanlun-app/index.html 的父子页通信桥接脚本与 MT5 缠论分析页面适配
_OPENORDERS_BRIDGE_JS = r"""(function(){
  'use strict';

  const PERIODS = [
    ['30m', 'M30 · 30分钟'],
    ['60m', 'H1 · 60分钟'],
    ['1d', 'D1 · 日线'],
    ['1w', 'W1 · 周线'],
  ];
  const BAR_COUNTS = [300, 500, 1000, 2000];

  const esc = (v) => String(v ?? '').replace(/[&<>"']/g, (ch) => ({
    '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;',
  }[ch]));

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

  function formatTime(value) {
    if (!value || !Number.isFinite(Date.parse(value))) return '尚未确定';
    try {
      if (window.ChanCore?.formatTime) {
        return window.ChanCore.formatTime(value, {year: 'always'});
      }
    } catch {}
    return value;
  }

  // ---------------- 局部术语 MT5 化 ----------------
  function localizeMt5Copy() {
    const searchInput = document.getElementById('productSearchInput');
    if (searchInput) {
      if (searchInput.placeholder !== '搜索 MT5 品种（如 XAUUSD、EURUSD）') {
        searchInput.placeholder = '搜索 MT5 品种（如 XAUUSD、EURUSD）';
      }
      if (searchInput.getAttribute('aria-label') !== '搜索 MT5 品种或本机数据') {
        searchInput.setAttribute('aria-label', '搜索 MT5 品种或本机数据');
      }
    }
    const openSearch = document.getElementById('openStockSearch');
    if (openSearch) {
      const desktop = openSearch.querySelector('.search-label-desktop');
      if (desktop && desktop.textContent.includes('证券')) {
        desktop.textContent = '搜索 MT5 品种或本机数据';
      }
    }
    const profileWatchLabel = document.querySelector('#nativeProfileCard dt');
    if (profileWatchLabel && profileWatchLabel.textContent === '自选证券') {
      profileWatchLabel.textContent = '自选品种';
    }
    const noteScopeOpt = document.querySelector('#noteScope option[value="current"]');
    if (noteScopeOpt && noteScopeOpt.textContent === '当前证券与周期') {
      noteScopeOpt.textContent = '当前品种与周期';
    }
    const importSymField = document.getElementById('importSymbol')?.closest('label');
    if (importSymField && importSymField.firstChild?.nodeType === 3
        && importSymField.firstChild.textContent.includes('证券代码')) {
      importSymField.firstChild.textContent = '品种代码 / 标识';
    }
  }

  // ---------------- MT5 缠论分析页（下拉搜索品种 + MT5 市场分类 + K 线数量） ----------------
  function mountMt5AnalysisView() {
    const view = document.getElementById('view-analysis');
    if (!view) return;
    const existing = document.getElementById('nativeAnalysisForm');
    if (existing && existing.dataset.mt5Adapted === '1') {
      return;
    }

    let selectedSymbol = '';
    let selectedName = '';
    let dropdownItems = [];
    let activeIndex = -1;
    let dropdownOpen = false;
    let busy = false;
    let searchGen = 0;

    view.classList.add('product-view', 'native-analysis-view');
    view.setAttribute('aria-label', '缠论分析（MT5）');
    view.innerHTML =
      '<div class="product-page-heading"><div class="mt5-analysis-heading"><h1>缠论分析</h1><span class="mt5-badge">MT5 实盘行情</span></div></div>' +
      '<form id="nativeAnalysisForm" class="native-analysis-form" data-mt5-adapted="1" autocomplete="off">' +
        '<label class="native-analysis-field">' +
          '<span class="mt5-field-head"><span>市场分类</span><span class="mt5-field-meta" id="mt5CatalogSummary">正在同步 MT5 品种目录…</span></span>' +
          '<select id="mt5AnalysisMarket" aria-label="MT5 市场分类">' +
            '<option value="">MT5 全部品种</option>' +
            '<option value="__featured__">常用与收藏品种</option>' +
          '</select>' +
        '</label>' +
        '<div class="native-analysis-field">' +
          '<div class="mt5-field-head">' +
            '<label for="mt5AnalysisSymbol">品种</label>' +
            '<span class="mt5-field-meta"><button type="button" id="mt5RefreshCatalog" class="mt5-link-btn">刷新品种</button></span>' +
          '</div>' +
          '<div class="mt5-combobox-wrap" id="mt5ComboboxWrap">' +
            '<div class="mt5-combobox">' +
              '<input id="mt5AnalysisSymbol" type="text" role="combobox" aria-autocomplete="list" aria-controls="mt5AnalysisDropdown" aria-expanded="false" autocomplete="off" spellcheck="false" placeholder="选择或搜索 MT5 品种（如 XAUUSD、EURUSD、黄金）">' +
              '<div class="mt5-combobox-controls">' +
                '<button type="button" id="mt5ClearSymbol" class="mt5-combo-btn" aria-label="清空品种" title="清空" hidden>×</button>' +
                '<button type="button" id="mt5ToggleDropdown" class="mt5-combo-btn mt5-combo-chevron" aria-label="展开品种列表" title="展开/收起品种列表">' +
                  '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>' +
                '</button>' +
              '</div>' +
            '</div>' +
            '<div id="mt5AnalysisDropdown" class="mt5-dropdown" role="listbox" aria-label="MT5 品种下拉列表" hidden>' +
              '<div class="mt5-dropdown-head"><span id="mt5DropdownHeadText">MT5 品种列表</span><span>↑↓ 选择 · Enter 确认</span></div>' +
              '<div id="mt5DropdownList" class="mt5-dropdown-list"></div>' +
            '</div>' +
          '</div>' +
        '</div>' +
        '<fieldset class="native-analysis-period"><legend>K线周期</legend><div>' +
          PERIODS.map(([val, label]) =>
            '<label><input type="radio" name="nativePeriod" value="' + val + '"' + (val === '60m' ? ' checked' : '') + '><span>' + label + '</span></label>'
          ).join('') +
        '</div></fieldset>' +
        '<div class="mt5-fetch-row">' +
          '<label class="mt5-count-field"><span>拉取 K 线数量</span>' +
            '<select id="mt5AnalysisCount" aria-label="拉取 K 线数量">' +
              BAR_COUNTS.map((n) => '<option value="' + n + '"' + (n === 500 ? ' selected' : '') + '>' + n + ' 根</option>').join('') +
            '</select>' +
          '</label>' +
          '<label class="mt5-multi-toggle"><input type="checkbox" id="mt5AnalysisMulti" checked><span>同步四周期（M30 / H1 / D1 / W1）</span></label>' +
        '</div>' +
        '<dl class="native-analysis-range">' +
          '<div><dt>已载入数据范围</dt><dd id="mt5AnalysisRange">载入所选品种与周期后显示</dd></div>' +
          '<div><dt>当前观察截止</dt><dd id="mt5AnalysisCutoff">尚未载入</dd></div>' +
        '</dl>' +
        '<p id="mt5AnalysisStatus" class="native-analysis-status" role="status" aria-live="polite">选择或搜索 MT5 品种与周期，实时拉取已收盘 K 线进行完整历史前缀缠论计算。</p>' +
        '<button type="submit" id="mt5AnalysisSubmit" class="button primary">开始分析</button>' +
      '</form>' +
      '<section class="native-analysis-explanation"><h2>信号是结构观察的起点</h2><p>结合走势、中枢、力度与可知时间核对。形成中、已形成及后续失效分别保留，分析结果可在图表中逐项查看。</p></section>' +
      '<section class="native-analysis-loaded"><h2>已载入品种</h2><div id="mt5AnalysisLoaded"></div></section>';

    const form = document.getElementById('nativeAnalysisForm');
    const marketSelect = document.getElementById('mt5AnalysisMarket');
    const wrap = document.getElementById('mt5ComboboxWrap');
    const input = document.getElementById('mt5AnalysisSymbol');
    const clearBtn = document.getElementById('mt5ClearSymbol');
    const toggleBtn = document.getElementById('mt5ToggleDropdown');
    const dropdown = document.getElementById('mt5AnalysisDropdown');
    const dropdownHead = document.getElementById('mt5DropdownHeadText');
    const dropdownList = document.getElementById('mt5DropdownList');
    const countSelect = document.getElementById('mt5AnalysisCount');
    const multiCheck = document.getElementById('mt5AnalysisMulti');
    const rangeEl = document.getElementById('mt5AnalysisRange');
    const cutoffEl = document.getElementById('mt5AnalysisCutoff');
    const statusEl = document.getElementById('mt5AnalysisStatus');
    const submitBtn = document.getElementById('mt5AnalysisSubmit');
    const loadedEl = document.getElementById('mt5AnalysisLoaded');
    const catalogSummary = document.getElementById('mt5CatalogSummary');
    const refreshCatalogBtn = document.getElementById('mt5RefreshCatalog');

    function setStatus(msg, isError = false) {
      if (!statusEl) return;
      statusEl.textContent = msg;
      statusEl.classList.toggle('product-error', Boolean(isError));
    }

    function currentPeriod() {
      return form.querySelector('input[name="nativePeriod"]:checked')?.value || '60m';
    }

    function syncClearBtn() {
      clearBtn.hidden = !input.value.trim();
    }

    function setDropdownOpen(open) {
      dropdownOpen = Boolean(open);
      dropdown.hidden = !dropdownOpen;
      wrap.classList.toggle('is-open', dropdownOpen);
      input.setAttribute('aria-expanded', String(dropdownOpen));
      if (!dropdownOpen) {
        activeIndex = -1;
        input.removeAttribute('aria-activedescendant');
      }
    }

    function setActive(index) {
      if (!dropdownItems.length) {
        activeIndex = -1;
        return;
      }
      activeIndex = ((index % dropdownItems.length) + dropdownItems.length) % dropdownItems.length;
      const buttons = dropdownList.querySelectorAll('.mt5-dropdown-option');
      buttons.forEach((btn, i) => {
        const sel = i === activeIndex;
        btn.setAttribute('aria-selected', String(sel));
        if (sel) {
          input.setAttribute('aria-activedescendant', btn.id);
          btn.scrollIntoView({block: 'nearest'});
        }
      });
    }

    function pickSymbol(sym, desc) {
      selectedSymbol = String(sym || '').trim();
      selectedName = desc || selectedSymbol;
      input.value = selectedSymbol;
      syncClearBtn();
      setDropdownOpen(false);
      setStatus('已选择品种 ' + selectedSymbol + '，确认周期后点击「开始分析」实时拉取 MT5 K 线。');
      refreshContextView();
    }

    async function renderDropdown(queryText) {
      const gen = ++searchGen;
      const market = window.ChanMarket;
      if (!market) return;
      const q = String(queryText ?? input.value ?? '').trim();
      const cat = marketSelect.value || '';
      const res = await market.search(q, {category: cat, limit: 80});
      if (gen !== searchGen) return;

      const items = res.stocks.slice();
      const upperQ = q.toUpperCase();
      if (upperQ && !items.some((it) => it.symbol.toUpperCase() === upperQ)) {
        items.push({
          symbol: upperQ,
          shortName: upperQ,
          description: '直接向 MT5 请求此品种代码',
          category: '自定义输入',
          favorite: false,
          isDefault: false,
          loaded: false,
          custom: true,
        });
      }
      dropdownItems = items;
      activeIndex = -1;
      dropdownHead.textContent = res.message || 'MT5 品种列表';

      if (!items.length) {
        dropdownList.innerHTML = '<div class="mt5-dropdown-empty">未找到匹配品种，可直接输入 MT5 品种代码（如 XAUUSD）</div>';
        return;
      }

      dropdownList.innerHTML = items.map((item, idx) => {
        const tags = [];
        if (item.favorite) tags.push('<span class="mt5-opt-tag is-fav">收藏</span>');
        if (item.loaded) tags.push('<span class="mt5-opt-tag is-loaded">已载入</span>');
        if (!item.favorite && item.isDefault) tags.push('<span class="mt5-opt-tag">常用</span>');
        if (item.custom) tags.push('<span class="mt5-opt-tag">直接输入</span>');
        const right = [item.description, item.category].filter(Boolean).join(' · ');
        return (
          '<button type="button" role="option" id="mt5Opt' + idx + '" class="mt5-dropdown-option" data-mt5-opt="' + idx + '" aria-selected="false">' +
            '<span class="mt5-opt-main"><strong>' + esc(item.symbol) + '</strong>' + tags.join('') + '</span>' +
            '<span class="mt5-opt-desc">' + esc(right) + '</span>' +
          '</button>'
        );
      }).join('');
    }

    async function populateMarketCategories(force = false) {
      const market = window.ChanMarket;
      if (!market) return;
      if (force) catalogSummary.textContent = '正在刷新 MT5 品种目录…';
      const st = await market.loadCatalog(force);
      const prev = marketSelect.value;
      const opts = [
        '<option value="">MT5 全部品种（' + st.symbols.length + '）</option>',
        '<option value="__featured__">常用与收藏品种</option>',
      ];
      for (const cat of st.categories || []) {
        opts.push('<option value="' + esc(cat.name) + '">' + esc(cat.name) + '（' + cat.count + '）</option>');
      }
      marketSelect.innerHTML = opts.join('');
      if ([...marketSelect.options].some((o) => o.value === prev)) {
        marketSelect.value = prev;
      }
      catalogSummary.textContent = st.degraded
        ? '常用列表兜底（可手输任意品种）'
        : ('已连接 MT5 · 共 ' + st.symbols.length + ' 个品种');
      if (!selectedSymbol && !input.value.trim()) {
        // 默认预填当前已载入的 MT5 品种或 XAUUSD
        const ctx = window.ChanWorkbench?.context?.();
        const activeDs = ctx?.dataset && !ctx.dataset.synthetic ? ctx.dataset : null;
        const defaultSym = activeDs?.instrument_id
          || st.symbols.find((s) => s.symbol.toUpperCase().startsWith('XAUUSD'))?.symbol
          || st.symbols[0]?.symbol
          || 'XAUUSD';
        selectedSymbol = defaultSym;
        input.value = defaultSym;
        syncClearBtn();
      }
      refreshContextView();
      if (dropdownOpen) void renderDropdown(input.value);
    }

    function refreshContextView() {
      const ctx = window.ChanWorkbench?.context?.();
      const datasets = Array.isArray(ctx?.datasets) ? ctx.datasets : [];
      const period = currentPeriod();
      const targetSym = (selectedSymbol || input.value || '').trim().toUpperCase();

      const matched = datasets
        .filter((d) => d && typeof d.instrument_id === 'string'
          && d.instrument_id.toUpperCase() === targetSym && d.timeframe === period)
        .slice()
        .sort((a, b) => (Date.parse(b.bars?.at(-1)?.timestamp) || 0) - (Date.parse(a.bars?.at(-1)?.timestamp) || 0))[0];

      const bars = matched?.bars || [];
      rangeEl.textContent = bars.length
        ? (formatTime(bars[0].timestamp) + ' — ' + formatTime(bars.at(-1).timestamp) + '（' + bars.length + ' 根）')
        : '点击「开始分析」后从 MT5 实时载入';
      cutoffEl.textContent = matched?.id === ctx?.dataset?.id
        ? formatTime(ctx?.step?.as_of)
        : (bars.length ? '载入后按完整已收盘 K 线确定' : '尚未载入');

      // 汇总已载入品种：MT5 实盘排在前，合成示例排在后
      const grouped = new Map();
      for (const d of datasets) {
        if (!d || typeof d.instrument_id !== 'string') continue;
        const key = d.instrument_id;
        let entry = grouped.get(key);
        if (!entry) {
          entry = {
            symbol: d.instrument_id,
            name: d.display_name || d.instrument_id,
            synthetic: Boolean(d.synthetic),
            tfs: new Set(),
          };
          grouped.set(key, entry);
        }
        if (d.timeframe) entry.tfs.add(d.timeframe);
      }
      const list = [...grouped.values()].sort((a, b) => {
        if (a.synthetic !== b.synthetic) return a.synthetic ? 1 : -1;
        return a.symbol.localeCompare(b.symbol);
      });

      const tfOrder = ['30m', '60m', '1d', '1w'];
      const tfShort = {'30m': 'M30', '60m': 'H1', '1d': 'D1', '1w': 'W1'};
      loadedEl.innerHTML = list.length
        ? list.slice(0, 16).map((item) => {
            const tfText = tfOrder.filter((t) => item.tfs.has(t)).map((t) => tfShort[t]).join(' / ');
            const sub = item.synthetic
              ? ('示例 · ' + item.symbol)
              : ('MT5' + (tfText ? (' · ' + tfText) : ''));
            return '<button type="button" class="' + (item.synthetic ? 'is-synth' : 'is-mt5') + '" data-mt5-loaded="' + esc(item.symbol) + '">' +
              '<span>' + esc(item.name) + '</span>' +
              '<small>' + esc(sub) + '</small>' +
            '</button>';
          }).join('')
        : '<p class="product-muted">尚无已载入品种，请从上方下拉选择 MT5 品种并开始分析。</p>';
    }

    // 下拉交互事件
    input.addEventListener('focus', () => {
      if (busy) return;
      setDropdownOpen(true);
      // 聚焦时若输入框等于已选中品种，默认展示完整列表方便直接切换
      const q = selectedSymbol && input.value.trim().toUpperCase() === selectedSymbol.toUpperCase() ? '' : input.value;
      void renderDropdown(q);
    });
    input.addEventListener('click', () => {
      if (busy) return;
      if (!dropdownOpen) {
        setDropdownOpen(true);
        const q = selectedSymbol && input.value.trim().toUpperCase() === selectedSymbol.toUpperCase() ? '' : input.value;
        void renderDropdown(q);
      }
    });
    input.addEventListener('input', () => {
      selectedSymbol = '';
      syncClearBtn();
      setDropdownOpen(true);
      void renderDropdown(input.value);
      refreshContextView();
    });
    input.addEventListener('keydown', (event) => {
      if (event.isComposing) return;
      if (event.key === 'ArrowDown') {
        event.preventDefault();
        if (!dropdownOpen) {
          setDropdownOpen(true);
          void renderDropdown(input.value).then(() => setActive(0));
        } else {
          setActive(activeIndex + 1);
        }
      } else if (event.key === 'ArrowUp') {
        event.preventDefault();
        if (dropdownOpen) setActive(activeIndex <= 0 ? dropdownItems.length - 1 : activeIndex - 1);
      } else if (event.key === 'Escape') {
        if (dropdownOpen) {
          event.preventDefault();
          setDropdownOpen(false);
        }
      } else if (event.key === 'Enter' && dropdownOpen && dropdownItems.length) {
        event.preventDefault();
        const chosen = dropdownItems[activeIndex >= 0 ? activeIndex : 0];
        if (chosen) pickSymbol(chosen.symbol, chosen.description);
      }
    });

    clearBtn.addEventListener('click', () => {
      selectedSymbol = '';
      input.value = '';
      syncClearBtn();
      setDropdownOpen(true);
      void renderDropdown('');
      input.focus();
      refreshContextView();
    });

    toggleBtn.addEventListener('click', () => {
      if (busy) return;
      if (dropdownOpen) {
        setDropdownOpen(false);
      } else {
        setDropdownOpen(true);
        void renderDropdown('');
        input.focus();
      }
    });

    // 使用 pointerdown 防止点击选项前被 document 外部关闭拦截
    dropdownList.addEventListener('pointerdown', (event) => {
      const btn = event.target.closest('[data-mt5-opt]');
      if (!btn) return;
      event.preventDefault();
      const item = dropdownItems[Number(btn.dataset.mt5Opt)];
      if (item) pickSymbol(item.symbol, item.description);
    });

    document.addEventListener('pointerdown', (event) => {
      if (dropdownOpen && !wrap.contains(event.target)) {
        setDropdownOpen(false);
      }
    });

    marketSelect.addEventListener('change', () => {
      if (dropdownOpen) {
        void renderDropdown(input.value.trim().toUpperCase() === selectedSymbol.toUpperCase() ? '' : input.value);
      }
    });

    refreshCatalogBtn.addEventListener('click', () => {
      void populateMarketCategories(true);
    });

    form.addEventListener('change', (event) => {
      if (event.target.name === 'nativePeriod') refreshContextView();
    });

    loadedEl.addEventListener('click', (event) => {
      const btn = event.target.closest('[data-mt5-loaded]');
      if (!btn || busy) return;
      const sym = btn.dataset.mt5Loaded;
      if (!sym) return;
      // 合成示例直接打开本机已载入数据；MT5 品种回填到下拉框便于选周期分析
      const ctx = window.ChanWorkbench?.context?.();
      const ds = (ctx?.datasets || []).find((d) => d.instrument_id === sym && d.synthetic);
      if (ds) {
        window.ChanWorkbench.selectDataset(ds.id);
        window.ChanWorkbench.navigate('workbench');
        return;
      }
      pickSymbol(sym, '');
      input.focus();
    });

    form.addEventListener('submit', async (event) => {
      event.preventDefault();
      if (busy) return;
      const rawSym = (selectedSymbol || input.value || '').trim();
      const matchedItem = window.ChanMarket?.getState?.().byUpper?.get(rawSym.toUpperCase());
      const sym = matchedItem ? matchedItem.symbol : rawSym;
      if (!sym) {
        setStatus('请先从下拉列表选择或输入一个 MT5 品种（如 XAUUSD）。', true);
        setDropdownOpen(true);
        void renderDropdown('');
        input.focus();
        return;
      }
      const period = currentPeriod();
      const count = Number(countSelect.value) || 500;
      const multi = Boolean(multiCheck.checked);
      setDropdownOpen(false);

      busy = true;
      for (const ctrl of form.querySelectorAll('input,select,button')) ctrl.disabled = true;
      submitBtn.textContent = '正在拉取 MT5 K 线…';
      setStatus('正在从 MT5 读取 ' + sym + ' ' + (window.ChanMarket?.TF_LABELS?.[period] || period) + '（' + count + ' 根' + (multi ? ' · 含四周期联动' : '') + '）…');

      try {
        const wb = await waitForWorkbench(15000);
        const bundle = await window.ChanMarket.load(sym, period, {
          count,
          multi,
          preserveRequestedId: false,
        });
        if (typeof wb.setStructureScope === 'function') {
          wb.setStructureScope('primary_model');
        }
        await wb.importBundle(bundle.dataset, bundle.sources, {followLatest: true});
        if (typeof wb.resetChartView === 'function') {
          try { wb.resetChartView(); } catch {}
        }
        if (typeof wb.navigate === 'function') {
          wb.navigate('workbench');
        }
        selectedSymbol = bundle.resolvedSymbol || sym;
        input.value = selectedSymbol;
        syncClearBtn();
        const warnText = bundle.warnings?.length ? ('；部分周期略过：' + bundle.warnings.join('；')) : '';
        setStatus('已载入 ' + selectedSymbol + '（' + bundle.bars + ' 根已收盘 K 线）' + warnText);
        refreshContextView();
      } catch (err) {
        setStatus((err && err.message) || 'MT5 行情载入失败，请确认终端已连接并重试。', true);
      } finally {
        busy = false;
        for (const ctrl of form.querySelectorAll('input,select,button')) ctrl.disabled = false;
        submitBtn.textContent = '开始分析';
      }
    });

    void populateMarketCategories(false);
    refreshContextView();

    // 订阅工作台上下文变化，自动刷新已载入数据范围与品种清单
    if (window.ChanApp?.subscribe) {
      window.ChanApp.subscribe(() => {
        localizeMt5Copy();
        refreshContextView();
      });
    }
  }

  // ---------------- K 线图缩放控制条 + 快捷键 + 触控板双指/窄屏滚轮缩放 ----------------
  function mountChartZoomControls() {
    const stage = document.getElementById('chartStage');
    if (!stage || document.getElementById('ooZoomBar')) return;

    const bar = document.createElement('div');
    bar.id = 'ooZoomBar';
    bar.className = 'oo-zoom-bar';
    bar.setAttribute('role', 'toolbar');
    bar.setAttribute('aria-label', 'K线图缩放控制');
    bar.innerHTML =
      '<button type="button" class="oo-zoom-btn is-pan" data-oo-zoom="panLeft" title="向左平移历史 (←)" aria-label="向左平移">‹</button>' +
      '<button type="button" class="oo-zoom-btn is-pan" data-oo-zoom="panRight" title="向右平移最新 (→)" aria-label="向右平移">›</button>' +
      '<span class="oo-zoom-sep is-pan" aria-hidden="true"></span>' +
      '<button type="button" class="oo-zoom-btn" data-oo-zoom="out" title="缩小 K 线 (-)" aria-label="缩小 K 线">−</button>' +
      '<input type="range" id="ooZoomSlider" class="oo-zoom-slider" min="0" max="100" step="1" value="50" aria-label="K线缩放比例" title="拖动调节 K 线疏密">' +
      '<button type="button" class="oo-zoom-btn" data-oo-zoom="in" title="放大 K 线 (+)" aria-label="放大 K 线">＋</button>' +
      '<span id="ooZoomInfo" class="oo-zoom-info">—</span>' +
      '<span class="oo-zoom-sep" aria-hidden="true"></span>' +
      '<button type="button" class="oo-zoom-btn is-preset" data-oo-bars="60" title="显示最近 60 根 K 线">60</button>' +
      '<button type="button" class="oo-zoom-btn is-preset" data-oo-bars="150" title="显示最近 150 根 K 线">150</button>' +
      '<button type="button" class="oo-zoom-btn is-preset" data-oo-zoom="fit" title="显示全部已载入 K 线">全图</button>' +
      '<button type="button" class="oo-zoom-btn" data-oo-zoom="reset" title="复位视图与价格轴 (0)" aria-label="复位视图">↺</button>' +
      '<button type="button" class="oo-zoom-btn" data-oo-zoom="fullscreen" title="全屏查看图表" aria-label="全屏查看">⛶</button>';
    stage.appendChild(bar);

    const slider = document.getElementById('ooZoomSlider');
    const infoEl = document.getElementById('ooZoomInfo');
    let syncingSlider = false;

    function getChartMetrics() {
      const wb = window.ChanWorkbench;
      if (!wb || typeof wb.context !== 'function') return null;
      const ctx = wb.context();
      const total = Number(ctx?.step?.count || ctx?.dataset?.bars?.length || 0);
      if (!total) return null;
      const vp = wb.viewport?.();
      const r = vp?.range || {start: 0, end: 100};
      const start = Math.max(0, Math.min(100, Number(r.start) || 0));
      const end = Math.max(start + 0.1, Math.min(100, Number(r.end) || 100));
      const widthPct = end - start;
      const visibleBars = Math.max(1, Math.min(total, Math.round((widthPct / 100) * total)));
      const minWidthPct = Math.min(100, (Math.min(15, total) / total) * 100);
      return {wb, ctx, vp, total, start, end, widthPct, visibleBars, minWidthPct};
    }

    function applyRange(wb, vp, start, end) {
      if (!wb || !vp || typeof wb.restoreViewport !== 'function') return;
      const s = Math.max(0, Math.min(100, start));
      const e = Math.max(s + 0.2, Math.min(100, end));
      try {
        wb.restoreViewport({...vp, range: {start: s, end: e}});
      } catch {}
    }

    function setVisibleBars(targetBars) {
      const m = getChartMetrics();
      if (!m) return;
      const clamped = Math.max(Math.min(15, m.total), Math.min(m.total, Number(targetBars) || 150));
      const widthPct = (clamped / m.total) * 100;
      // 保持右端贴近当前观察右沿（查看最新 K 线时固定贴右）
      const end = m.end >= 98 ? 100 : m.end;
      const start = Math.max(0, end - widthPct);
      applyRange(m.wb, m.vp, start, Math.min(100, start + widthPct));
    }

    function panBy(direction) {
      const m = getChartMetrics();
      if (!m || m.widthPct >= 99.5) return;
      const delta = m.widthPct * 0.25 * direction;
      let start = m.start + delta;
      let end = m.end + delta;
      if (start < 0) { end -= start; start = 0; }
      if (end > 100) { start -= (end - 100); end = 100; }
      applyRange(m.wb, m.vp, Math.max(0, start), Math.min(100, end));
    }

    function toggleFullscreen() {
      const btn = document.querySelector('[data-product-action="fullscreen"]');
      if (btn) {
        btn.click();
        return;
      }
      const target = document.querySelector('#view-workbench .workspace') || document.documentElement;
      if (document.fullscreenElement) {
        document.exitFullscreen?.().catch(() => {});
      } else {
        target.requestFullscreen?.().catch(() => {});
      }
    }

    function syncZoomUI() {
      const m = getChartMetrics();
      if (!m) {
        bar.hidden = true;
        return;
      }
      bar.hidden = false;
      infoEl.textContent = m.visibleBars + ' / ' + m.total + ' 根';

      // 对数映射：slider=0 -> 全图（100%），slider=100 -> 最大放大（minWidthPct）
      const ratioMax = Math.max(1.01, 100 / Math.max(0.5, m.minWidthPct));
      const ratioCur = Math.max(1, 100 / Math.max(0.5, m.widthPct));
      const pos = Math.round(Math.max(0, Math.min(100, (Math.log(ratioCur) / Math.log(ratioMax)) * 100)));
      syncingSlider = true;
      slider.value = String(pos);
      syncingSlider = false;

      bar.querySelectorAll('.oo-zoom-btn.is-preset').forEach((btn) => {
        const wantBars = Number(btn.dataset.ooBars);
        const isFit = btn.dataset.ooZoom === 'fit';
        const active = isFit
          ? m.widthPct >= 99
          : (wantBars > 0 && Math.abs(m.visibleBars - Math.min(wantBars, m.total)) <= 3 && m.widthPct < 99);
        btn.classList.toggle('is-active', active);
      });
    }

    bar.addEventListener('click', (event) => {
      const btn = event.target.closest('button');
      if (!btn) return;
      event.stopPropagation();
      const wb = window.ChanWorkbench;
      if (!wb) return;
      if (btn.dataset.ooBars) {
        setVisibleBars(Number(btn.dataset.ooBars));
        syncZoomUI();
        return;
      }
      const action = btn.dataset.ooZoom;
      try {
        if (action === 'in') wb.zoom?.(0.74);
        else if (action === 'out') wb.zoom?.(1.35);
        else if (action === 'fit') wb.fit?.();
        else if (action === 'reset') wb.resetChartView?.();
        else if (action === 'panLeft') panBy(-1);
        else if (action === 'panRight') panBy(1);
        else if (action === 'fullscreen') toggleFullscreen();
      } catch {}
      syncZoomUI();
    });

    slider.addEventListener('input', () => {
      if (syncingSlider) return;
      const m = getChartMetrics();
      if (!m) return;
      const ratioMax = Math.max(1.01, 100 / Math.max(0.5, m.minWidthPct));
      const val = Number(slider.value) / 100;
      const widthPct = Math.max(m.minWidthPct, Math.min(100, 100 / Math.pow(ratioMax, val)));
      const anchorRight = m.end >= 98;
      let start, end;
      if (anchorRight) {
        end = 100;
        start = Math.max(0, 100 - widthPct);
      } else {
        const center = (m.start + m.end) / 2;
        start = Math.max(0, Math.min(center - widthPct / 2, 100 - widthPct));
        end = Math.min(100, start + widthPct);
      }
      applyRange(m.wb, m.vp, start, end);
      infoEl.textContent = Math.max(1, Math.round((widthPct / 100) * m.total)) + ' / ' + m.total + ' 根';
    });

    // 防止缩放栏上的指针/滚轮事件透传到底层画布
    bar.addEventListener('pointerdown', (e) => e.stopPropagation());
    bar.addEventListener('wheel', (e) => e.stopPropagation(), {passive: true});

    // 触控板双指捏合（ctrlKey wheel）及窄视口（<=760px，上游禁用了 mouseWheel）补齐滚轮缩放
    stage.addEventListener('wheel', (event) => {
      if (event.target.closest('#ooZoomBar')) return;
      const narrow = window.innerWidth <= 760;
      if (!event.ctrlKey && !narrow) return;
      if (event.cancelable) event.preventDefault();
      const wb = window.ChanWorkbench;
      if (!wb || typeof wb.zoom !== 'function') return;
      if (Math.abs(event.deltaY) < 1) return;
      try {
        wb.zoom(event.deltaY < 0 ? 0.84 : 1.19);
        syncZoomUI();
      } catch {}
    }, {capture: true, passive: false});

    // 图表页键盘快捷缩放与平移（+ / - / 0 / ← / →）
    document.addEventListener('keydown', (event) => {
      if (event.isComposing || event.altKey || event.metaKey) return;
      if (event.target?.closest?.('input,textarea,select,[contenteditable="true"]')) return;
      const wbView = document.getElementById('view-workbench');
      if (!wbView || !wbView.classList.contains('active')) return;
      const wb = window.ChanWorkbench;
      if (!wb) return;
      if (event.key === '+' || event.key === '=') {
        event.preventDefault();
        try { wb.zoom?.(0.74); syncZoomUI(); } catch {}
      } else if (event.key === '-' || event.key === '_') {
        event.preventDefault();
        try { wb.zoom?.(1.35); syncZoomUI(); } catch {}
      } else if (event.key === '0' && !event.ctrlKey) {
        event.preventDefault();
        try { wb.resetChartView?.(); syncZoomUI(); } catch {}
      } else if (event.key === 'ArrowLeft' && !event.ctrlKey) {
        event.preventDefault();
        panBy(-1); syncZoomUI();
      } else if (event.key === 'ArrowRight' && !event.ctrlKey) {
        event.preventDefault();
        panBy(1); syncZoomUI();
      }
    });

    window.addEventListener('chan-chart-window', syncZoomUI);
    if (window.ChanApp?.subscribe) {
      window.ChanApp.subscribe(syncZoomUI);
    }
    syncZoomUI();
  }

  // 等待 ChanApp / ChanWorkbench 就绪后初始化 MT5 适配层，并通知父窗口工作台已就绪
  waitForWorkbench(20000)
    .then(() => {
      mountMt5AnalysisView();
      mountChartZoomControls();
      localizeMt5Copy();
      // 若 chan-native-navigation 稍晚挂载，二次确认文案本地化
      setTimeout(() => { mountMt5AnalysisView(); mountChartZoomControls(); localizeMt5Copy(); }, 350);
      setTimeout(() => { mountMt5AnalysisView(); mountChartZoomControls(); localizeMt5Copy(); }, 1200);
      window.addEventListener('hashchange', () => {
        setTimeout(() => { mountMt5AnalysisView(); mountChartZoomControls(); localizeMt5Copy(); }, 60);
      });
      postParent({type: 'openorders:chanlun-ready'});
    })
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
        if (typeof wb.navigate === 'function') {
          wb.navigate('workbench');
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
        # 同一品种四周期（30m/60m/1d/1w）必须共享一致的 source 字段，
        # 以便上游 research-core.js 的 R.compatible() 认定为同源多周期并启用多周期联动。
        "source": "OpenOrdersNext MT5 实时已收盘 K 线",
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
        """返回由 OpenOrders 注入的同源桥接脚本与 MT5 适配样式。"""
        clean = rel_path.lstrip("/")
        if clean == "openorders-engine-client.js":
            return (
                _OPENORDERS_ENGINE_CLIENT_JS.encode("utf-8"),
                "application/javascript; charset=utf-8",
            )
        if clean == "openorders-mt5-market.js":
            return (
                _OPENORDERS_MT5_MARKET_JS.encode("utf-8"),
                "application/javascript; charset=utf-8",
            )
        if clean == "openorders-mt5.css":
            return (
                _OPENORDERS_MT5_CSS.encode("utf-8"),
                "text/css; charset=utf-8",
            )
        if clean == "openorders-bridge.js":
            return (
                _OPENORDERS_BRIDGE_JS.encode("utf-8"),
                "application/javascript; charset=utf-8",
            )
        return None

    def patch_index_html(self, raw_bytes: bytes) -> bytes:
        """对 index.html 做最小化同源补丁：去掉 Pyodide 预加载、接入原生引擎与 MT5 品种适配。"""
        html = raw_bytes.decode("utf-8")
        ver = self._app_version or "0.30.4"
        # 1. 移除 Pyodide WASM 预加载标签（已改为 FastAPI 原生 Python 执行）
        html = re.sub(
            r'<link\s+rel="(?:preload|modulepreload)"\s+href="vendor/pyodide/[^"]*"[^>]*>\s*',
            "",
            html,
        )
        # 2. 注入 MT5 适配样式（遵守 CSP style-src 'self'）
        mt5_css_tag = f'<link rel="stylesheet" href="openorders-mt5.css?v={ver}">'
        if "openorders-mt5.css" not in html:
            if "</head>" in html:
                html = html.replace("</head>", mt5_css_tag + "\n</head>", 1)
            else:
                html = mt5_css_tag + "\n" + html
        # 3. 替换 engine-client.js 为原生 FastAPI 客户端，并在 chan-product-runtime.js 之前注入 MT5 行情适配器
        html = re.sub(
            r'<script\s+defer\s+src="app/engine-client\.js(?:\?[^"]*)?"\s*></script>',
            (
                f'<script defer src="openorders-engine-client.js?v={ver}"></script>'
                f'<script defer src="openorders-mt5-market.js?v={ver}"></script>'
            ),
            html,
            count=1,
        )
        # 4. 尾部注入同源桥接与 MT5 分析页适配脚本（遵守 CSP script-src 'self'）
        bridge_tag = f'<script defer src="openorders-bridge.js?v={ver}"></script>'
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
