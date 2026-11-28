# -*- coding: utf-8 -*-
"""与 .NET(EF Core)共享数据库的口径工具。

- 时间:EF 把 DateTime 存为 UTC 文本(yyyy-MM-dd HH:mm:ss.fffffff);
  读写都按 UTC,展示层再转本地。
- 凭证:AiConfiguration.Secret 若以 CfDJ8 开头是 DataProtection
  密文,先经 dataprotection 模块按 .NET 密钥环解密(用途链与
  .NET 的 CreateProtector 一致),解出即沿用;只有密钥环缺失/
  保护形态不支持/HMAC 不符时才读作 None 表示需重录。其余按
  明文读(与 .NET 的 ReadSecret 同口径,含 Bearer 前缀剥离;
  解密路径与 .NET 一样不对解出的明文做剥离/去空白)。
  Python 写回明文,.NET 侧同样能读,双系统并行不互斥。
- 密码:ASP.NET Core Identity 的 PBKDF2 哈希格式可双向兼容——
  Python 能校验旧库里的哈希,也能按同一格式生成新哈希,
  在新系统改的密码旧系统同样认。
"""

from __future__ import annotations

import base64
import hashlib
import hmac
import os
from datetime import datetime, timezone

_PROTECTED_PREFIX = "CfDJ8"

# AiConfiguration.Secret 的用途链:应用名 + .NET 版
# CreateProtector("OpenOrders.AiSecrets.v1"),与 .NET 一字不差。
AI_SECRET_PURPOSES = ("OpenOrders", "OpenOrders.AiSecrets.v1")


def is_protected(value) -> bool:
    return isinstance(value, str) and value.startswith(_PROTECTED_PREFIX)


def decrypt_protected(value, purposes=AI_SECRET_PURPOSES) -> str | None:
    """CfDJ8 密文按 DataProtection 解密;解不了返回 None(降级,不抛)。"""
    if not is_protected(value):
        return None
    try:
        from . import dataprotection
        return dataprotection.decrypt(str(value).strip(), purposes)
    except Exception:
        return None


def read_secret(value, purposes=AI_SECRET_PURPOSES) -> str | None:
    """按 .NET 口径读凭证:CfDJ8 先解密,解不了返回 None,其余明文。

    解密成功时与 .NET 的 Unprotect 一样原样返回(不剥 Bearer、
    不去空白);明文路径才做 Bearer 前缀剥离与去空白。
    """
    if value is None:
        return ""
    if is_protected(value):
        return decrypt_protected(value, purposes)
    text = str(value)
    if text.lower().startswith("bearer "):
        text = text[7:]
    return text.strip()


def utc_now() -> datetime:
    return datetime.now(timezone.utc)


def utc_text(moment: datetime | None = None) -> str:
    moment = moment or utc_now()
    return moment.strftime("%Y-%m-%d %H:%M:%S.%f")


def parse_dt(value) -> datetime | None:
    """解析 EF 文本时间为 aware UTC datetime(容忍多种写法)。"""
    if value is None or value == "":
        return None
    if isinstance(value, datetime):
        return value if value.tzinfo else value.replace(
            tzinfo=timezone.utc)
    text = str(value).strip().replace("T", " ")
    for fmt in ("%Y-%m-%d %H:%M:%S.%f", "%Y-%m-%d %H:%M:%S",
                "%Y-%m-%d"):
        try:
            return datetime.strptime(text[:26], fmt).replace(
                tzinfo=timezone.utc)
        except ValueError:
            continue
    return None


def date_text(value) -> str:
    moment = parse_dt(value)
    return moment.strftime("%Y-%m-%d") if moment else ""


# ---------- ASP.NET Core Identity 密码哈希 ----------

_PRF = {0: "sha1", 1: "sha256", 2: "sha512"}
_PRF_IDS = {"sha1": 0, "sha256": 1, "sha512": 2}


def verify_identity_hash(password: str, hashed: str) -> bool:
    """校验 Identity 哈希(v2/v3 格式)。"""
    try:
        data = base64.b64decode(hashed)
    except Exception:
        return False
    if not data:
        return False
    if data[0] == 0x00:  # v2: PBKDF2-HMACSHA1, 1000 次, 盐 16, 子钥 32
        salt, subkey = data[1:17], data[17:49]
        calc = hashlib.pbkdf2_hmac("sha1", password.encode(), salt,
                                   1000, dklen=32)
        return hmac.compare_digest(calc, subkey)
    if data[0] != 0x01 or len(data) < 13:
        return False
    prf = int.from_bytes(data[1:5], "big")
    iterations = int.from_bytes(data[5:9], "big")
    salt_len = int.from_bytes(data[9:13], "big")
    salt = data[13:13 + salt_len]
    subkey = data[13 + salt_len:]
    if prf not in _PRF or not salt or not subkey:
        return False
    calc = hashlib.pbkdf2_hmac(_PRF[prf], password.encode(), salt,
                               iterations, dklen=len(subkey))
    return hmac.compare_digest(calc, subkey)


def hash_identity(password: str, iterations: int = 100000) -> str:
    """按 Identity v3 格式生成哈希(.NET 侧可直接校验)。"""
    salt = os.urandom(16)
    subkey = hashlib.pbkdf2_hmac("sha256", password.encode(), salt,
                                 iterations, dklen=32)
    payload = (b"\x01" + _PRF_IDS["sha256"].to_bytes(4, "big")
               + iterations.to_bytes(4, "big")
               + len(salt).to_bytes(4, "big") + salt + subkey)
    return base64.b64encode(payload).decode()
