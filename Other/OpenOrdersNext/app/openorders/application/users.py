# -*- coding: utf-8 -*-
"""
用户与登录(应用服务,直连旧库 Users 表):

  - 用户就是 .NET 版的 AppUser(Id 为 Guid 文本、UserName、
    PasswordHash、CreatedUtc、PasswordChangedUtc),没有角色与
    启用列:管理权限只认环境变量引导管理员;
  - 密码哈希是 ASP.NET Core Identity 格式,Python 校验与生成
    都与之兼容(ef.verify_identity_hash / hash_identity),在
    任一系统改的密码另一系统同样认;
  - 会话令牌 = sha256("openorders:" + 用户名 + ":" + 密码哈希),
    改密即失效;环境变量管理员(OPENORDERS_ADMIN_PASSWORD)的
    令牌与旧版单密码模式同值,已有会话不失效。
  - 引导管理员的密码是安装时生成的初始密码:未改密前(边车库
    local_settings 没有 admin_password_hash)登录后必须先改密,
    中间件会拦住其余接口;改密把 Identity 格式哈希写入边车库,
    此后只认新密码,环境变量里的初始密码与旧令牌同时失效。
    找回办法:删掉边车库该键即恢复为初始密码登录。
"""

from __future__ import annotations

import hashlib
import os
import secrets
import uuid

from ..infrastructure.persistence import ef, sidecar
from .errors import ServiceError

# 边车库 local_settings 里引导管理员改密后的密码哈希键
ADMIN_PASSWORD_HASH_KEY = "admin_password_hash"


def _env_admin_password() -> str:
    return os.environ.get("OPENORDERS_ADMIN_PASSWORD", "admin")


def _admin_password_hash() -> str:
    """引导管理员改密后的哈希(边车库);空串表示仍在用初始密码。"""
    return sidecar.get_setting(ADMIN_PASSWORD_HASH_KEY, "")


def env_admin_token() -> str:
    return hashlib.sha256(
        f"openorders:{_env_admin_password()}".encode()).hexdigest()


def user_token(username: str, password_hash: str) -> str:
    return hashlib.sha256(
        f"openorders:{username}:{password_hash}".encode()).hexdigest()


class UserService:
    def __init__(self, connect):
        self._connect = connect

    # ---------- 认证 ----------

    def authenticate(self, username: str, password: str):
        """返回 (用户名, 会话令牌);失败返回 None。"""
        username = (username or "").strip()
        conn = self._connect()
        try:
            if username:
                # .NET Identity 按 NormalizedUserName 查人,用户名大小写
                # 不敏感;SQLite 默认大小写敏感,这里对齐 .NET 行为,
                # 并以库里存的原始大小写为准生成令牌。
                row = conn.execute(
                    "SELECT * FROM Users WHERE UserName=? COLLATE NOCASE",
                    (username,)).fetchone()
                if row is not None and ef.verify_identity_hash(
                        password, row["PasswordHash"]):
                    stored = row["UserName"]
                    return stored, user_token(stored,
                                              row["PasswordHash"])
            if username in ("", "admin"):
                override = _admin_password_hash()
                if override:
                    # 已改密:只认新密码,初始密码不再可用
                    if ef.verify_identity_hash(password, override):
                        return "admin", user_token("admin", override)
                elif secrets.compare_digest(
                        password, _env_admin_password()):
                    return "admin", env_admin_token()
            return None
        finally:
            conn.close()

    def validate_token(self, token: str):
        if not token:
            return None
        override = _admin_password_hash()
        if override:
            if secrets.compare_digest(
                    token, user_token("admin", override)):
                return "admin"
        elif secrets.compare_digest(token, env_admin_token()):
            return "admin"
        conn = self._connect()
        try:
            rows = conn.execute(
                "SELECT UserName, PasswordHash FROM Users").fetchall()
            for row in rows:
                if secrets.compare_digest(
                        token, user_token(row["UserName"],
                                          row["PasswordHash"])):
                    return row["UserName"]
            return None
        finally:
            conn.close()

    def is_admin(self, username: str) -> bool:
        # 旧库 Users 表没有角色列,管理权限只给引导管理员
        return username == "admin"

    def admin_must_change_password(self) -> bool:
        """引导管理员仍在用初始密码(未改密)时为真,登录后强制改密。"""
        return not _admin_password_hash()

    # ---------- 管理(以用户名为标识) ----------

    def list_users(self) -> list[dict]:
        conn = self._connect()
        try:
            rows = conn.execute(
                "SELECT UserName, CreatedUtc FROM Users"
                " ORDER BY UserName").fetchall()
            return [{"id": r["UserName"], "username": r["UserName"],
                     "role": "user", "enabled": True,
                     "created_at": ef.utc_text(
                         ef.parse_dt(r["CreatedUtc"]) or ef.utc_now())}
                    for r in rows]
        finally:
            conn.close()

    def create_user(self, username: str, password: str,
                    role: str = "user") -> dict:
        # 用户拍板:系统只保留一个用户,禁用新建用户(2026-11-28)。
        raise ServiceError("已禁用新建用户:系统只保留一个用户", 403)
        username = (username or "").strip()
        if not username or len(username) > 64:
            raise ServiceError("用户名必填且不超过 64 字", 400)
        if username == "admin":
            raise ServiceError("admin 为保留的引导管理员,请换个用户名", 400)
        if len(password or "") < 6:
            raise ServiceError("密码至少 6 位", 400)
        conn = self._connect()
        try:
            exists = conn.execute(
                "SELECT Id FROM Users WHERE UserName=?",
                (username,)).fetchone()
            if exists:
                raise ServiceError("同名用户已存在", 400)
            stamp = ef.utc_text()
            conn.execute(
                "INSERT INTO Users (Id, UserName, PasswordHash,"
                " CreatedUtc, PasswordChangedUtc) VALUES (?, ?, ?, ?, ?)",
                (str(uuid.uuid4()), username,
                 ef.hash_identity(password), stamp, stamp))
            conn.commit()
            return {"id": username, "username": username}
        finally:
            conn.close()

    def update_user(self, username: str, payload: dict) -> None:
        conn = self._connect()
        try:
            row = conn.execute(
                "SELECT * FROM Users WHERE UserName=?",
                (username,)).fetchone()
            if row is None:
                raise ServiceError("用户不存在", 404)
            new_password = str(payload.get("password", ""))
            if new_password:
                if len(new_password) < 6:
                    raise ServiceError("密码至少 6 位", 400)
                conn.execute(
                    "UPDATE Users SET PasswordHash=?,"
                    " PasswordChangedUtc=? WHERE UserName=?",
                    (ef.hash_identity(new_password), ef.utc_text(),
                     username))
                conn.commit()
        finally:
            conn.close()

    def delete_user(self, username: str, current_username: str) -> None:
        if username == current_username:
            raise ServiceError("不能删除当前登录的账号", 400)
        conn = self._connect()
        try:
            row = conn.execute(
                "SELECT Id FROM Users WHERE UserName=?",
                (username,)).fetchone()
            if row is None:
                raise ServiceError("用户不存在", 404)
            conn.execute("DELETE FROM Users WHERE UserName=?",
                         (username,))
            conn.commit()
        finally:
            conn.close()

    def change_password(self, username: str, old_password: str,
                        new_password: str) -> str:
        """改密成功返回新会话令牌(调用方据此刷新 cookie)。"""
        if len(new_password or "") < 6:
            raise ServiceError("新密码至少 6 位", 400)
        if username == "admin":
            override = _admin_password_hash()
            if override:
                ok = ef.verify_identity_hash(old_password, override)
            else:
                ok = secrets.compare_digest(
                    old_password, _env_admin_password())
            if not ok:
                raise ServiceError("原密码不正确", 400)
            new_hash = ef.hash_identity(new_password)
            sidecar.set_setting(ADMIN_PASSWORD_HASH_KEY, new_hash)
            return user_token("admin", new_hash)
        conn = self._connect()
        try:
            row = conn.execute(
                "SELECT * FROM Users WHERE UserName=?",
                (username,)).fetchone()
            if row is None or not ef.verify_identity_hash(
                    old_password, row["PasswordHash"]):
                raise ServiceError("原密码不正确", 400)
            new_hash = ef.hash_identity(new_password)
            conn.execute(
                "UPDATE Users SET PasswordHash=?, PasswordChangedUtc=?"
                " WHERE UserName=?",
                (new_hash, ef.utc_text(), username))
            conn.commit()
            return user_token(row["UserName"], new_hash)
        finally:
            conn.close()
