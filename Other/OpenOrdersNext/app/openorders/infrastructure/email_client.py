# -*- coding: utf-8 -*-
"""
邮件发送(基础设施层):SMTP 发送与系统邮件配置读写。

配置口径:以共享主库 AiConfigurations 的 email 行为准——与老 .NET
AiEmailService 同口径:Kind='email' 且 Enabled 的行取 Id 最小一行
作为系统通知配置;Content 是 AiEmailSettings 的 PascalCase JSON
(Host/Port/Security/UserName/FromAddress/FromName/ToAddress,
Security 只取 ssl / starttls),Secret 是 SMTP 授权码,读取经
ef.read_secret 解 DataProtection 密文,写回按本项目约定存明文
(.NET 侧 ReadSecret 同样可读)。主库没有启用的 email 行时回退
边车库 local_settings 的 email_config(新系统早期口径),保证
没有老配置的环境不回归。

load 返回的字典在页面字段(host/port/use_ssl/username/password/
from_addr/to_addr)之外还带:security(ssl/starttls/空,发送时用)、
from_name(老配置的发件人显示名,页面无此字段但回写时保留)、
source(main_db/sidecar)、has_password、secret_unreadable
(Secret 是密文但本机解不开,password 按空处理且回写时不动
Secret 列,避免把老授权码冲掉)、_row_id(主库行 Id,仅内部用)。
"""

from __future__ import annotations

import json
import smtplib
import sqlite3
import ssl
from email.message import EmailMessage

from .persistence import ef

_PAGE_FIELDS = ("host", "port", "use_ssl", "username", "password",
                "from_addr", "to_addr")


def _settings_value(settings: dict, name: str):
    """AiEmailSettings JSON 字段按 PascalCase 存,读取时大小写不敏感。"""
    for key, value in settings.items():
        if key.lower() == name.lower():
            return value
    return None


def _load_main_email(main_connect) -> dict | None:
    try:
        conn = main_connect()
    except Exception:
        return None
    try:
        row = conn.execute(
            "SELECT Id, Content, Secret FROM AiConfigurations"
            " WHERE Kind='email' AND Enabled=1 ORDER BY Id LIMIT 1"
        ).fetchone()
    except sqlite3.Error:
        return None
    finally:
        conn.close()
    if row is None:
        return None
    try:
        settings = json.loads(row["Content"] or "")
        if not isinstance(settings, dict):
            settings = {}
    except ValueError:
        settings = {}
    security = str(_settings_value(settings, "Security") or "")
    security = security.strip().lower()
    if security not in ("ssl", "starttls"):
        security = "ssl"
    secret = ef.read_secret(row["Secret"])
    return {
        "host": str(_settings_value(settings, "Host") or ""),
        "port": int(_settings_value(settings, "Port") or 465),
        "use_ssl": security == "ssl",
        "security": security,
        "username": str(_settings_value(settings, "UserName") or ""),
        "password": secret or "",
        "from_addr": str(_settings_value(settings, "FromAddress")
                         or ""),
        "from_name": str(_settings_value(settings, "FromName") or ""),
        "to_addr": str(_settings_value(settings, "ToAddress") or ""),
        "source": "main_db",
        "has_password": bool(secret),
        "secret_unreadable": secret is None
            and ef.is_protected(row["Secret"]),
        "_row_id": row["Id"],
    }


def _load_sidecar_email(sidecar_connect) -> dict:
    conn = sidecar_connect()
    try:
        row = conn.execute(
            "SELECT value FROM local_settings WHERE key='email_config'"
        ).fetchone()
        data = {}
        if row is not None:
            try:
                parsed = json.loads(row["value"])
                if isinstance(parsed, dict):
                    data = parsed
            except ValueError:
                data = {}
    finally:
        conn.close()
    config = {key: data[key] for key in _PAGE_FIELDS if key in data}
    config["security"] = "ssl" if config.get("use_ssl", True) else ""
    config["source"] = "sidecar"
    config["has_password"] = bool(config.get("password"))
    config["secret_unreadable"] = False
    return config


def load_email_config(main_connect, sidecar_connect) -> dict:
    """系统邮件配置:主库 email 行优先,无则回退边车库。"""
    main = _load_main_email(main_connect)
    if main is not None:
        return main
    return _load_sidecar_email(sidecar_connect)


def _save_main_email(main_connect, config: dict) -> None:
    settings = {
        "Host": str(config.get("host", "")),
        "Port": int(config.get("port", 465)),
        "Security": "ssl" if config.get("use_ssl", True)
            else "starttls",
        "UserName": str(config.get("username", "")),
        "FromAddress": str(config.get("from_addr", "")),
        "FromName": str(config.get("from_name", "")),
        "ToAddress": str(config.get("to_addr", "")),
    }
    content = json.dumps(settings, ensure_ascii=False)
    conn = main_connect()
    try:
        if config.get("secret_unreadable") \
                and not config.get("password"):
            # 授权码是解不开的密文且本次没填新值:只回写 Content,
            # 不动 Secret 列,保住老系统保存的授权码。
            conn.execute(
                "UPDATE AiConfigurations SET Content=?"
                " WHERE Id=? AND Kind='email'",
                (content, config["_row_id"]))
        else:
            conn.execute(
                "UPDATE AiConfigurations SET Content=?, Secret=?"
                " WHERE Id=? AND Kind='email'",
                (content, str(config.get("password", "")),
                 config["_row_id"]))
        conn.commit()
    finally:
        conn.close()


def _save_sidecar_email(sidecar_connect, config: dict) -> None:
    data = {key: config[key] for key in _PAGE_FIELDS if key in config}
    conn = sidecar_connect()
    try:
        conn.execute(
            "INSERT INTO local_settings (key, value)"
            " VALUES ('email_config', ?)"
            " ON CONFLICT(key) DO UPDATE SET value=excluded.value",
            (json.dumps(data, ensure_ascii=False),))
        conn.commit()
    finally:
        conn.close()


def save_email_config(main_connect, sidecar_connect,
                      config: dict) -> None:
    """按配置来源回写:主库来源写回原 email 行,其余写边车库。"""
    if config.get("source") == "main_db" and config.get("_row_id"):
        _save_main_email(main_connect, config)
    else:
        _save_sidecar_email(sidecar_connect, config)


def send_email(config: dict, subject: str, text: str,
               to_addr: str = "") -> tuple[bool, str]:
    host = str(config.get("host", "")).strip()
    from_addr = str(config.get("from_addr", "")).strip()
    recipient = (to_addr or str(config.get("to_addr", ""))).strip()
    if not host or not from_addr or not recipient:
        return False, "邮件配置不完整(需 SMTP 主机、发件人、收件人)"
    security = str(config.get("security", "")).strip().lower()
    use_ssl = bool(config.get("use_ssl", True))
    if "port" in config and config["port"]:
        port = int(config["port"])
    elif security == "starttls":
        port = 587
    elif security == "ssl" or use_ssl:
        port = 465
    else:
        port = 25
    message = EmailMessage()
    from_name = str(config.get("from_name", "")).strip()
    message["From"] = f"{from_name} <{from_addr}>" if from_name \
        else from_addr
    message["To"] = recipient
    message["Subject"] = subject
    message.set_content(text)
    try:
        if security == "starttls":
            server = smtplib.SMTP(host, port, timeout=15)
        elif security == "ssl" or use_ssl:
            server = smtplib.SMTP_SSL(
                host, port, timeout=15,
                context=ssl.create_default_context())
        else:
            server = smtplib.SMTP(host, port, timeout=15)
        with server:
            if security == "starttls":
                server.starttls(context=ssl.create_default_context())
            username = str(config.get("username", "")).strip()
            if username:
                server.login(username, str(config.get("password", "")))
            server.send_message(message)
        return True, ""
    except Exception as e:
        return False, str(e)
