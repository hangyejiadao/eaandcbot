"""cTrader Open API 凭据安全读取与保存。

凭据优先从环境变量读取；本地交互式使用时写入操作系统凭据管理器（keyring），
绝不写入 Git 工作区、源码、日志或明文配置文件。
"""
from __future__ import annotations

from dataclasses import dataclass
import getpass
import os
from typing import Any

SERVICE_NAME = "EAHubs.GoldShortMlBot"
CLIENT_ID_KEY = "ctrader_client_id"
CLIENT_SECRET_KEY = "ctrader_client_secret"
ACCESS_TOKEN_KEY = "ctrader_access_token"
REFRESH_TOKEN_KEY = "ctrader_refresh_token"
ACCOUNT_ID_KEY = "ctrader_account_id"
TOKEN_EXPIRES_AT_KEY = "ctrader_token_expires_at"
REDIRECT_URI_KEY = "ctrader_redirect_uri"
HOST_KEY = "ctrader_host"

ENV_KEYS = {
    "client_id": "CTRADER_CLIENT_ID",
    "client_secret": "CTRADER_CLIENT_SECRET",
    "redirect_uri": "CTRADER_REDIRECT_URI",
    "host": "CTRADER_HOST",
    "access_token": "CTRADER_ACCESS_TOKEN",
    "refresh_token": "CTRADER_REFRESH_TOKEN",
    "account_id": "CTRADER_ACCOUNT_ID",
    "token_expires_at": "CTRADER_TOKEN_EXPIRES_AT",
}

KEYRING_KEYS = {
    "client_id": CLIENT_ID_KEY,
    "client_secret": CLIENT_SECRET_KEY,
    "access_token": ACCESS_TOKEN_KEY,
    "refresh_token": REFRESH_TOKEN_KEY,
    "account_id": ACCOUNT_ID_KEY,
    "token_expires_at": TOKEN_EXPIRES_AT_KEY,
    "redirect_uri": REDIRECT_URI_KEY,
    "host": HOST_KEY,
}

DEFAULT_REDIRECT_URI = "http://localhost:8080/callback"
DEFAULT_HOST = "demo"


@dataclass(frozen=True)
class OpenApiCredentials:
    """一次 Open API 会话所需凭据；token 字段允许为空。"""

    client_id: str
    client_secret: str
    redirect_uri: str
    host: str
    access_token: str | None = None
    refresh_token: str | None = None
    account_id: int | None = None
    token_expires_at: int | None = None


def _keyring_module():
    """延迟导入 keyring，使离线训练环境不强制安装 Open API 依赖。"""
    try:
        import keyring  # type: ignore

        return keyring
    except ImportError:
        return None


def get_setting(name: str, required: bool = False) -> str | None:
    """按环境变量优先、系统凭据管理器次之读取单个配置。

    Args:
        name: 逻辑配置名，必须在 ENV_KEYS 中。
        required: 为 True 时缺失配置直接抛错。

    Returns:
        配置字符串；未配置时返回 None。

    Raises:
        KeyError: name 不是受支持的逻辑配置名。
        RuntimeError: required=True 且配置缺失。
    """
    if name not in ENV_KEYS:
        raise KeyError(f"未知配置名: {name}")

    value = os.environ.get(ENV_KEYS[name])
    if value:
        return value.strip()

    keyring = _keyring_module()
    if keyring is not None and name in KEYRING_KEYS:
        try:
            stored = keyring.get_password(SERVICE_NAME, KEYRING_KEYS[name])
        except Exception:
            stored = None
        if stored:
            return stored.strip()

    if required:
        raise RuntimeError(
            f"缺少配置 {name}。请先运行 set-credentials 写入系统凭据管理器，"
            f"或设置环境变量 {ENV_KEYS[name]}。"
        )
    return None


def set_setting(name: str, value: str) -> None:
    """把单个非空配置写入操作系统凭据管理器。

    Args:
        name: 逻辑配置名；仅允许持久化 token、账号和客户端配置。
        value: 待保存的配置值；函数不会打印该值。

    Returns:
        None。

    Raises:
        KeyError: name 不是可持久化的配置名。
        RuntimeError: keyring 不可用。
    """
    if name not in KEYRING_KEYS:
        raise KeyError(f"配置 {name} 不支持写入凭据管理器")
    keyring = _keyring_module()
    if keyring is None:
        raise RuntimeError("未安装 keyring，无法安全保存配置。请安装 requirements-openapi.txt")
    keyring.set_password(SERVICE_NAME, KEYRING_KEYS[name], value.strip())


def prompt_for_application_credentials() -> tuple[str, str]:
    """交互式读取 Client ID 与 Client Secret，避免明文出现在终端历史。

    Args:
        无。

    Returns:
        (client_id, client_secret)。

    Raises:
        RuntimeError: 用户提交空值。
    """
    client_id = input("cTrader Open API Client ID: ").strip()
    client_secret = getpass.getpass("cTrader Open API Client Secret (输入不回显): ").strip()
    if not client_id or not client_secret:
        raise RuntimeError("Client ID 和 Client Secret 都不能为空")
    return client_id, client_secret


def load_credentials(require_access_token: bool = False) -> OpenApiCredentials:
    """加载完整配置并执行基本格式校验。

    Args:
        require_access_token: 是否要求存在 access token。

    Returns:
        OpenApiCredentials。

    Raises:
        RuntimeError: 必要配置缺失或账号 ID 非整数。
    """
    account_text = get_setting("account_id")
    account_id = int(account_text) if account_text else None
    expiry_text = get_setting("token_expires_at")
    credentials = OpenApiCredentials(
        client_id=get_setting("client_id", True) or "",
        client_secret=get_setting("client_secret", True) or "",
        redirect_uri=get_setting("redirect_uri") or DEFAULT_REDIRECT_URI,
        host=(get_setting("host") or DEFAULT_HOST).lower(),
        access_token=get_setting("access_token"),
        refresh_token=get_setting("refresh_token"),
        account_id=account_id,
        token_expires_at=int(expiry_text) if expiry_text else None,
    )
    if credentials.host not in {"demo", "live"}:
        raise RuntimeError("CTRADER_HOST 只能是 demo 或 live")
    if require_access_token and not credentials.access_token:
        raise RuntimeError("缺少 access token，请先完成 OAuth 授权或设置 CTRADER_ACCESS_TOKEN")
    return credentials


def save_token_response(token: dict[str, Any]) -> None:
    """把 OAuth token 响应写入系统凭据管理器，不记录任何 token 明文。

    Args:
        token: cTrader token endpoint 返回的字典。

    Returns:
        None。

    Raises:
        RuntimeError: 响应缺少 access token。
    """
    access_token = token.get("accessToken") or token.get("access_token")
    if not access_token:
        raise RuntimeError("token 响应缺少 accessToken")
    refresh_token = token.get("refreshToken") or token.get("refresh_token")
    set_setting("access_token", str(access_token))
    if refresh_token:
        set_setting("refresh_token", str(refresh_token))
    expires_in = token.get("expiresIn") or token.get("expires_in")
    if expires_in:
        import time

        set_setting("token_expires_at", str(int(time.time()) + int(expires_in) - 60))
