# -*- coding: utf-8 -*-
"""
授权(应用服务,对应 .NET 版 LicenseSettingsService +
LicenseMonitorService + LicenseGateMiddleware,口径忠实复刻):

  - 授权码为 64 位十六进制,保存时向博客授权服务校验
    (https://hangyejiadao.vip/License/Verify);
  - 校验结果缓存应用名/有效期;服务明确答复无授权时清除有效期
    缓存,闸门立即锁定;临时故障只记失败消息,不清缓存;
  - 也可按当前 MT5 交易账号校验(/License/VerifyByAccount);
  - 闸门状态:无授权 NoLicense / 有效 Valid / 过期 Locked;
    剩余天数按北京时间日期计算;
  - 监控循环:启动 30 秒后首查,成功每小时复查,失败 5 分钟重试,
    账号取自当前 MT5 档案绑定的 MCP 终端;
  - 闸门可由环境变量 OPENORDERS_LICENSE_GATE=0 关闭(迁移期运维
    开关),默认开启与 .NET 版一致。
"""

from __future__ import annotations

import json
import os
import time
import urllib.request
from datetime import datetime, timedelta, timezone

from ..infrastructure.persistence.db import now_str
from .errors import ServiceError

DEFAULT_VERIFY_URL = "https://hangyejiadao.vip/License/Verify"
DEFAULT_VERIFY_BY_ACCOUNT_URL = \
    "https://hangyejiadao.vip/License/VerifyByAccount"
VERIFY_TIMEOUT = 10
_BEIJING = timezone(timedelta(hours=8))


def gate_enabled() -> bool:
    return os.environ.get("OPENORDERS_LICENSE_GATE", "1") != "0"


def validate_license_key(key: str) -> str:
    candidate = (key or "").strip().lower()
    if not candidate:
        raise ServiceError("授权码不能为空。", 400)
    if len(candidate) != 64:
        raise ServiceError("授权码长度不正确,应为 64 位十六进制字符。", 400)
    if any(c not in "0123456789abcdef" for c in candidate):
        raise ServiceError("授权码只能包含十六进制字符(0-9、a-f)。", 400)
    return candidate


def mask_license_key(key: str) -> str:
    if len(key) <= 10:
        return key
    return key[:6] + "…" + key[-4:]


def _post_json(url: str, payload: dict) -> dict:
    data = json.dumps(payload).encode("utf-8")
    request = urllib.request.Request(
        url, data=data, method="POST",
        headers={"Content-Type": "application/json",
                 "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64)"
                               " OpenOrdersPy/1.0"})
    with urllib.request.urlopen(request, timeout=VERIFY_TIMEOUT) as resp:
        return json.loads(resp.read().decode("utf-8"))


class LicenseService:
    def __init__(self, connect, verify_url: str = DEFAULT_VERIFY_URL,
                 verify_by_account_url: str =
                 DEFAULT_VERIFY_BY_ACCOUNT_URL):
        self._connect = connect
        self._verify_url = verify_url
        self._verify_by_account_url = verify_by_account_url

    # ---------- 存储(直连旧库 LicenseSettings 单行) ----------
    # ProtectedLicenseKey 是 .NET DataProtection 密文,Python 读
    # 不出、也写不进:本服务永不触碰该列,只维护校验缓存字段;
    # 按账号校验不需要授权码原文,是共享库下的主校验路径。在
    # Python 里录入的新授权码会即时向博客校验并更新缓存,但密文
    # 列保持原样(若从未在 .NET 保存过,has_license 以最近一次
    # 校验成功+有到期日认定)。

    def _row(self, conn):
        raw = conn.execute(
            "SELECT * FROM LicenseSettings ORDER BY Id LIMIT 1"
        ).fetchone()
        if raw is None:
            return None
        from ..infrastructure.persistence import ef
        return {
            "_id": raw["Id"],
            "_protected_key": raw["ProtectedLicenseKey"] or "",
            "license_key": "",
            "trading_account": raw["TradingAccount"] or "",
            "application_name": raw["ApplicationName"] or "",
            "app_key": raw["AppKey"] or "",
            "start_date": ef.date_text(raw["StartDate"]),
            "expire_date": ef.date_text(raw["ExpireDate"]),
            "last_verified_at": ef.utc_text(
                ef.parse_dt(raw["LastVerifiedUtc"]) or ef.utc_now())
            if raw["LastVerifiedUtc"] else "",
            "last_verify_succeeded": bool(raw["LastVerifySucceeded"]),
            "last_verify_message": raw["LastVerifyMessage"] or "",
        }

    def _save(self, conn, row: dict) -> None:
        from ..infrastructure.persistence import ef
        start = (row.get("start_date") or "")[:10]
        expire = (row.get("expire_date") or "")[:10]
        verified = ef.parse_dt(row.get("last_verified_at"))
        params = (
            row.get("trading_account", "") or None,
            row.get("application_name", "") or None,
            row.get("app_key", "") or None,
            f"{start} 00:00:00" if start else None,
            f"{expire} 00:00:00" if expire else None,
            ef.utc_text(verified) if verified else None,
            1 if row.get("last_verify_succeeded") else 0,
            row.get("last_verify_message", "") or None,
            ef.utc_text())
        if row.get("_id"):
            conn.execute(
                "UPDATE LicenseSettings SET TradingAccount=?,"
                " ApplicationName=?, AppKey=?, StartDate=?,"
                " ExpireDate=?, LastVerifiedUtc=?,"
                " LastVerifySucceeded=?, LastVerifyMessage=?,"
                " UpdatedBy='python', UpdatedUtc=? WHERE Id=?",
                params + (row["_id"],))
        else:
            conn.execute(
                "INSERT INTO LicenseSettings (ProtectedLicenseKey,"
                " TradingAccount, ApplicationName, AppKey, StartDate,"
                " ExpireDate, LastVerifiedUtc, LastVerifySucceeded,"
                " LastVerifyMessage, UpdatedBy, UpdatedUtc) VALUES"
                " ('', ?, ?, ?, ?, ?, ?, ?, ?, 'python', ?)",
                params)
        conn.commit()

    # ---------- 状态 ----------

    def get_status(self) -> dict:
        conn = self._connect()
        try:
            row = self._row(conn)
        finally:
            conn.close()
        if row is None:
            return {"has_license": False, "key_masked": "",
                    "trading_account": "", "application_name": "",
                    "app_key": "", "start_date": "", "expire_date": "",
                    "remaining_days": None, "gate_state": "NoLicense",
                    "last_verified_at": "", "last_verify_succeeded": False,
                    "last_verify_message": ""}
        expire = row["expire_date"] or ""
        remaining = None
        if expire:
            try:
                expire_date = datetime.strptime(
                    expire[:10], "%Y-%m-%d").date()
                today = datetime.now(_BEIJING).date()
                remaining = (expire_date - today).days
            except ValueError:
                remaining = None
        has = bool(row.get("_protected_key")) or bool(
            row["last_verify_succeeded"] and expire)
        if not has or remaining is None:
            gate = "NoLicense"
        elif remaining >= 0:
            gate = "Valid"
        else:
            gate = "Locked"
        return {
            "has_license": has,
            "key_masked": (mask_license_key(row["license_key"])
                           if row.get("license_key") else
                           ("已保存(.NET 加密,新系统不可读)" if has
                            else "")),
            "trading_account": row["trading_account"],
            "application_name": row["application_name"],
            "app_key": row["app_key"],
            "start_date": row["start_date"],
            "expire_date": expire,
            "remaining_days": remaining,
            "gate_state": gate,
            "last_verified_at": row["last_verified_at"],
            "last_verify_succeeded": bool(row["last_verify_succeeded"]),
            "last_verify_message": row["last_verify_message"],
        }

    # ---------- 校验 ----------

    def _apply_envelope(self, row: dict, envelope) -> None:
        if not envelope:
            row["last_verify_succeeded"] = False
            row["last_verify_message"] = "验证服务返回为空,请稍后重试。"
            return
        # 博客 ResultData 信封是 PascalCase(Success/Message/Data,
        # 数据里 ApplicationName/ExpireDate 等),与 .NET 客户端一样
        # 按大小写不敏感解析,否则成功也会被误读成失败。
        envelope = {str(k).lower(): v for k, v in envelope.items()}
        raw_data = envelope.get("data")
        if isinstance(raw_data, dict):
            envelope["data"] = {str(k).lower(): v
                                 for k, v in raw_data.items()}
        if not envelope.get("success"):
            # 服务明确答复无授权:确定结论,清除有效期缓存立即锁定
            row["last_verify_succeeded"] = False
            row["last_verify_message"] = \
                (envelope.get("message") or "").strip() \
                or "授权码无效或已停用。"
            row["application_name"] = ""
            row["start_date"] = ""
            row["expire_date"] = ""
            return
        data = envelope.get("data") or {}
        if not data.get("expiredate"):
            row["last_verify_succeeded"] = False
            row["last_verify_message"] = "验证服务返回的数据不完整,请稍后重试。"
            return
        row["last_verify_succeeded"] = True
        row["last_verify_message"] = \
            (envelope.get("message") or "").strip() or "授权有效。"
        row["application_name"] = data.get("applicationname") or ""
        row["app_key"] = data.get("appkey") or row.get("app_key", "")
        row["start_date"] = (data.get("startdate") or "")[:10]
        row["expire_date"] = (data.get("expiredate") or "")[:10]

    def _verify_core(self, row: dict, payload: dict, url: str) -> None:
        row["last_verified_at"] = now_str()
        try:
            envelope = _post_json(url, payload)
            self._apply_envelope(row, envelope)
        except urllib.error.HTTPError as e:
            row["last_verify_succeeded"] = False
            row["last_verify_message"] = \
                f"验证服务返回状态码 {e.code},请稍后重试。"
        except Exception:
            row["last_verify_succeeded"] = False
            row["last_verify_message"] = "暂时无法连接授权验证服务,请稍后重试。"

    def save_key(self, key: str) -> dict:
        normalized = validate_license_key(key)
        conn = self._connect()
        try:
            existing = self._row(conn)
            row = dict(existing) if existing else {}
            row["license_key"] = normalized
            self._verify_core(row, {"licenseKey": normalized},
                              self._verify_url)
            self._save(conn, row)
        finally:
            conn.close()
        return self.get_status()

    def refresh_by_account(self, account: str) -> dict:
        account = (account or "").strip()
        if not account:
            raise ServiceError("按交易账号校验时账号不能为空。", 400)
        conn = self._connect()
        try:
            existing = self._row(conn)
            row = dict(existing) if existing else {}
            if row.get("trading_account") != account:
                # 账号已切换:旧账号缓存一律无效,先清再校验
                row["application_name"] = ""
                row["app_key"] = ""
                row["start_date"] = ""
                row["expire_date"] = ""
            payload = {"account": account,
                       "appKey": row.get("app_key", "")}
            self._verify_core(row, payload, self._verify_by_account_url)
            row["trading_account"] = account
            self._save(conn, row)
        finally:
            conn.close()
        return self.get_status()

    def clear(self, updated_by: str) -> bool:
        """清除已保存的授权与全部验证缓存(同 .NET ClearAsync:
        整行删除 LicenseSettings);原本有设置返回 True。"""
        if not (updated_by or "").strip():
            raise ServiceError("清除授权设置时操作者不能为空。", 400)
        conn = self._connect()
        try:
            row = self._row(conn)
            if row is None:
                return False
            conn.execute("DELETE FROM LicenseSettings WHERE Id=?",
                         (row["_id"],))
            conn.commit()
            return True
        finally:
            conn.close()

    def verify_saved_key(self) -> dict:
        """重新校验:授权码是 .NET 密文读不出,改为按缓存的交易
        账号校验(不需要授权码原文);无账号缓存时保持现状。"""
        status = self.get_status()
        if not status["has_license"]:
            return status
        if status["trading_account"]:
            return self.refresh_by_account(status["trading_account"])
        return status


def run_license_monitor_loop(service: LicenseService,
                             account_provider, log,
                             poll_seconds: float = 30.0) -> None:
    """监控循环(口径同 .NET LicenseMonitorService):30 秒首查,
    成功每小时、失败 5 分钟复查;期间按 poll_seconds 轻量探测终端当前
    登录号,检测到账号切换即提前触发按账号校验。"""
    time.sleep(poll_seconds)
    next_verify_at = 0.0
    last_checked_account = ""
    while True:
        now = time.monotonic()
        account = ""
        try:
            account = (account_provider() or "").strip()
        except Exception as e:
            log(f"授权读取终端账号异常:{e}", "warn")
        cached_account = ""
        has_license = False
        try:
            current_status = service.get_status()
            cached_account = (current_status.get("trading_account") or "").strip()
            has_license = bool(current_status.get("has_license"))
        except Exception:
            pass
        account_changed = bool(account) and (
            (account != cached_account and (has_license or account != last_checked_account))
            or (bool(last_checked_account) and account != last_checked_account)
        )
        if account_changed or now >= next_verify_at:
            succeeded = False
            try:
                if account:
                    status = service.refresh_by_account(account)
                    last_checked_account = account
                    succeeded = bool(status["last_verify_succeeded"])
                    if not succeeded:
                        log(f"授权按账号校验未通过:{status['last_verify_message']}",
                            "warn")
                else:
                    status = service.verify_saved_key()
                    succeeded = bool(status["last_verify_succeeded"])
            except Exception as e:
                log(f"授权监控异常:{e}", "warn")
            next_verify_at = time.monotonic() + (3600 if succeeded else 300)
        time.sleep(poll_seconds)
