# -*- coding: utf-8 -*-
"""
邮件发送(基础设施层):SMTP 发送,配置存边车库设置 email_config
(JSON:{host, port, username, password, from_addr, to_addr,
use_ssl}),供定时任务邮件投递与磁盘告警等系统通知使用。
"""

from __future__ import annotations

import json
import smtplib
import ssl
from email.message import EmailMessage


def load_email_config(connect) -> dict:
    conn = connect()
    try:
        row = conn.execute(
            "SELECT value FROM local_settings WHERE key='email_config'"
        ).fetchone()
        if row is None:
            return {}
        try:
            data = json.loads(row["value"])
            return data if isinstance(data, dict) else {}
        except ValueError:
            return {}
    finally:
        conn.close()


def save_email_config(connect, config: dict) -> None:
    conn = connect()
    try:
        conn.execute(
            "INSERT INTO local_settings (key, value)"
            " VALUES ('email_config', ?)"
            " ON CONFLICT(key) DO UPDATE SET value=excluded.value",
            (json.dumps(config, ensure_ascii=False),))
        conn.commit()
    finally:
        conn.close()


def send_email(config: dict, subject: str, text: str,
               to_addr: str = "") -> tuple[bool, str]:
    host = str(config.get("host", "")).strip()
    from_addr = str(config.get("from_addr", "")).strip()
    recipient = (to_addr or str(config.get("to_addr", ""))).strip()
    if not host or not from_addr or not recipient:
        return False, "邮件配置不完整(需 SMTP 主机、发件人、收件人)"
    port = int(config.get("port", 465 if config.get("use_ssl", True)
                          else 25))
    message = EmailMessage()
    message["From"] = from_addr
    message["To"] = recipient
    message["Subject"] = subject
    message.set_content(text)
    try:
        if config.get("use_ssl", True):
            server = smtplib.SMTP_SSL(
                host, port, timeout=15,
                context=ssl.create_default_context())
        else:
            server = smtplib.SMTP(host, port, timeout=15)
        with server:
            username = str(config.get("username", "")).strip()
            if username:
                server.login(username, str(config.get("password", "")))
            server.send_message(message)
        return True, ""
    except Exception as e:
        return False, str(e)
