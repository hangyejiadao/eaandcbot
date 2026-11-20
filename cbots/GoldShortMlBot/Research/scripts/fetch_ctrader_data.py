"""cTrader Open API 历史数据命令行入口。

常用流程：
1. set-credentials 将客户端配置写入系统凭据管理器。
2. auth-url 浏览器授权，exchange-code 换 token。
3. fetch 下载 M5 OHLCV CSV，再交给 train_model.py 训练。
"""
from __future__ import annotations

import argparse
from datetime import datetime, timezone
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

from gold_short_ml.credentials import (  # noqa: E402
    DEFAULT_HOST,
    DEFAULT_REDIRECT_URI,
    get_setting,
    load_credentials,
    prompt_for_application_credentials,
    save_token_response,
    set_setting,
)
from gold_short_ml.openapi import (  # noqa: E402
    OpenApiSession,
    create_auth,
    ensure_access_token,
    write_m5_csv,
)


def parse_utc(text: str) -> datetime:
    """解析命令行 UTC 时间，支持 YYYY-MM-DD 和 ISO 8601。

    Args:
        text: 时间字符串；无时区时按 UTC 解释。

    Returns:
        带 UTC 时区的 datetime。

    Raises:
        argparse.ArgumentTypeError: 格式非法。
    """
    try:
        value = datetime.fromisoformat(text.replace("Z", "+00:00"))
    except ValueError as exc:
        raise argparse.ArgumentTypeError(f"非法时间: {text}") from exc
    return value.replace(tzinfo=timezone.utc) if value.tzinfo is None else value.astimezone(timezone.utc)


def add_connection_options(parser: argparse.ArgumentParser) -> None:
    """给子命令添加 host、redirect URI 与账号覆盖参数。

    Args:
        parser: 目标 argparse 子解析器。

    Returns:
        None。
    """
    parser.add_argument("--host", choices=["demo", "live"], help="Open API 环境；优先于凭据管理器")
    parser.add_argument("--redirect-uri", help="OAuth redirect URI；必须与应用后台完全一致")
    parser.add_argument("--account-id", type=int, help="ctidTraderAccountId；省略时使用首个授权账号")


def build_parser() -> argparse.ArgumentParser:
    """构造 Open API 数据获取命令树。

    Args:
        无。

    Returns:
        argparse.ArgumentParser。
    """
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)

    credentials = sub.add_parser("set-credentials", help="交互式保存 Client ID/Secret 到系统凭据管理器")
    credentials.add_argument("--host", choices=["demo", "live"], default=DEFAULT_HOST)
    credentials.add_argument("--redirect-uri", default=DEFAULT_REDIRECT_URI)

    status = sub.add_parser("status", help="只显示配置是否存在，不显示任何敏感值")
    add_connection_options(status)

    auth_url = sub.add_parser("auth-url", help="生成 OAuth 授权 URL")
    auth_url.add_argument("--scope", default="trading")
    add_connection_options(auth_url)

    exchange = sub.add_parser("exchange-code", help="用 OAuth authorization code 换取 token")
    exchange.add_argument("--code", required=True, help="浏览器回调中的 authorization code")
    add_connection_options(exchange)

    accounts = sub.add_parser("list-accounts", help="列出应用可访问的 cTrader 账号")
    add_connection_options(accounts)

    symbols = sub.add_parser("list-symbols", help="列出指定账号可用品种")
    symbols.add_argument("--filter", default="", help="名称包含的字符串，忽略大小写")
    add_connection_options(symbols)

    fetch = sub.add_parser("fetch", help="下载 M5 trendbars 并写出固定格式 CSV")
    fetch.add_argument("--symbol", required=True, help="cTrader 品种名，例如 GOLD 或 XAUUSD")
    fetch.add_argument("--from", dest="from_time", required=True, type=parse_utc, help="UTC 起始时间（含）")
    fetch.add_argument("--to", dest="to_time", required=True, type=parse_utc, help="UTC 结束时间（含）")
    fetch.add_argument("--out", type=Path, help="输出 CSV；省略时写 Research/datasets/ctrader")
    add_connection_options(fetch)
    return parser


def apply_overrides(args: argparse.Namespace) -> None:
    """把命令行覆盖项写入当前进程环境，不落盘敏感值。

    Args:
        args: 已解析命令参数。

    Returns:
        None。
    """
    if getattr(args, "host", None):
        import os
        os.environ["CTRADER_HOST"] = args.host
    if getattr(args, "redirect_uri", None):
        import os
        os.environ["CTRADER_REDIRECT_URI"] = args.redirect_uri
    if getattr(args, "account_id", None):
        import os
        os.environ["CTRADER_ACCOUNT_ID"] = str(args.account_id)


def run_twisted(builder) -> object:
    """启动 Twisted reactor 执行一个 Deferred 工厂并等待结果。

    Args:
        builder: 无参函数，返回 Twisted Deferred。

    Returns:
        Deferred 的最终值。

    Raises:
        BaseException: Deferred 失败时重新抛出原异常。
    """
    from twisted.internet import reactor

    state: dict[str, object] = {}
    deferred = builder()

    def on_success(value: object) -> None:
        state["value"] = value
        reactor.stop()

    def on_failure(failure) -> None:
        state["failure"] = failure
        reactor.stop()

    deferred.addCallbacks(on_success, on_failure)
    reactor.run()
    failure = state.get("failure")
    if failure is not None:
        failure.raiseException()
    return state.get("value")


def first_account_id(response) -> int:
    """从账号列表中提取第一个 ctidTraderAccountId。

    Args:
        response: ProtoOAGetAccountListByAccessTokenRes。

    Returns:
        账号 ID。

    Raises:
        RuntimeError: 授权范围内没有可用账号。
    """
    for account in response.ctidTraderAccount:
        return int(account.ctidTraderAccountId)
    raise RuntimeError("access token 下没有可用 cTrader 账号")


def print_accounts(response) -> None:
    """打印账号摘要，不输出任何 token。

    Args:
        response: ProtoOAGetAccountListByAccessTokenRes。

    Returns:
        None。
    """
    accounts = list(response.ctidTraderAccount)
    if not accounts:
        print("未找到授权账号")
        return
    for account in accounts:
        environment = "live" if bool(getattr(account, "isLive", False)) else "demo"
        login = getattr(account, "traderLogin", "")
        print(
            f"account_id={account.ctidTraderAccountId} environment={environment} "
            f"login={login} last_closing_deal={getattr(account, 'lastClosingDealTimestamp', 0)}"
        )


def command_set_credentials(args: argparse.Namespace) -> int:
    """交互式保存客户端配置，保证 secret 不回显且不进入 Git。

    Args:
        args: 命令参数。

    Returns:
        进程返回码 0。
    """
    client_id, client_secret = prompt_for_application_credentials()
    set_setting("client_id", client_id)
    set_setting("client_secret", client_secret)
    set_setting("host", args.host)
    set_setting("redirect_uri", args.redirect_uri)
    print("凭据已写入系统凭据管理器；项目目录不保存任何 secret。")
    return 0


def command_status(args: argparse.Namespace) -> int:
    """只报告关键配置是否存在，避免在终端泄露值。

    Args:
        args: 命令参数。

    Returns:
        进程返回码 0。
    """
    apply_overrides(args)
    names = ["client_id", "client_secret", "access_token", "refresh_token", "account_id"]
    for name in names:
        print(f"{name}: {'configured' if get_setting(name) else 'missing'}")
    return 0


def command_auth_url(args: argparse.Namespace) -> int:
    """生成浏览器 OAuth 授权 URL。

    Args:
        args: 命令参数。

    Returns:
        进程返回码 0。
    """
    apply_overrides(args)
    credentials = load_credentials(require_access_token=False)
    auth = create_auth(credentials)
    print(auth.getAuthUri(scope=args.scope))
    return 0


def command_exchange_code(args: argparse.Namespace) -> int:
    """使用 authorization code 换取 access/refresh token 并安全保存。

    Args:
        args: 命令参数。

    Returns:
        进程返回码 0；失败返回 2。

    Raises:
        RuntimeError: token endpoint 返回错误。
    """
    apply_overrides(args)
    credentials = load_credentials(require_access_token=False)
    token = create_auth(credentials).getToken(args.code)
    if not token.get("accessToken") and not token.get("access_token"):
        message = token.get("error_description") or token.get("error") or token
        raise RuntimeError(f"换取 token 失败: {message}")
    save_token_response(token)
    print("OAuth token 已保存到系统凭据管理器。")
    return 0


def command_list_accounts(args: argparse.Namespace) -> int:
    """连接 Open API 并列出授权账号。"""
    apply_overrides(args)
    credentials = ensure_access_token(load_credentials(require_access_token=True))
    session = OpenApiSession(credentials)
    deferred = session.connect()
    deferred.addCallback(lambda _: session.list_accounts())
    deferred.addCallback(print_accounts)
    deferred.addBoth(lambda result: (session.close(), result)[1])
    run_twisted(lambda: deferred)
    return 0


def command_list_symbols(args: argparse.Namespace) -> int:
    """连接 Open API 并列出指定账号的品种。"""
    apply_overrides(args)
    credentials = ensure_access_token(load_credentials(require_access_token=True))
    session = OpenApiSession(credentials)

    def after_connect(_):
        if credentials.account_id is not None:
            return session.authenticate_account(credentials.account_id).addCallback(lambda __: credentials.account_id)
        return session.list_accounts().addCallback(
            lambda response: session.authenticate_account(first_account_id(response)).addCallback(
                lambda __: first_account_id(response)
            )
        )

    def show_symbols(account_id):
        def render(response):
            needle = args.filter.lower()
            for symbol in response.symbol:
                if needle in symbol.symbolName.lower():
                    print(f"symbol_id={symbol.symbolId} name={symbol.symbolName} description={symbol.description}")
        return session.list_symbols(account_id).addCallback(render)

    deferred = session.connect()
    deferred.addCallback(after_connect)
    deferred.addCallback(show_symbols)
    deferred.addBoth(lambda result: (session.close(), result)[1])
    run_twisted(lambda: deferred)
    return 0


def command_fetch(args: argparse.Namespace) -> int:
    """下载 M5 trendbars 到经过质量审计的 CSV。"""
    apply_overrides(args)
    credentials = ensure_access_token(load_credentials(require_access_token=True))
    session = OpenApiSession(credentials)

    def after_connect(_):
        if credentials.account_id is not None:
            return session.authenticate_account(credentials.account_id).addCallback(lambda __: credentials.account_id)
        return session.list_accounts().addCallback(
            lambda response: session.authenticate_account(first_account_id(response)).addCallback(
                lambda __: first_account_id(response)
            )
        )

    def fetch_for_account(account_id):
        def use_symbols(response):
            symbol = next(
                (item for item in response.symbol if item.symbolName.lower() == args.symbol.lower()),
                None,
            )
            if symbol is None:
                raise RuntimeError(f"账号 {account_id} 未找到品种 {args.symbol}")
            print(f"使用 account_id={account_id} symbol_id={symbol.symbolId} symbol={symbol.symbolName}")

            def save(rows):
                output = args.out
                if output is None:
                    start_text = args.from_time.strftime("%Y%m%d")
                    end_text = args.to_time.strftime("%Y%m%d")
                    output = ROOT / "datasets" / "ctrader" / f"{symbol.symbolName}_M5_{start_text}_{end_text}.csv"
                return str(write_m5_csv(rows, output, symbol.symbolName))

            return session.get_trendbars(account_id, symbol.symbolId, args.from_time, args.to_time).addCallback(save)

        return session.list_symbols(account_id).addCallback(use_symbols)

    deferred = session.connect()
    deferred.addCallback(after_connect)
    deferred.addCallback(fetch_for_account)
    deferred.addBoth(lambda result: (session.close(), result)[1])
    run_twisted(lambda: deferred)
    return 0


def main() -> int:
    """解析命令并执行；所有失败都以非零退出码返回。"""
    args = build_parser().parse_args()
    handlers = {
        "set-credentials": command_set_credentials,
        "status": command_status,
        "auth-url": command_auth_url,
        "exchange-code": command_exchange_code,
        "list-accounts": command_list_accounts,
        "list-symbols": command_list_symbols,
        "fetch": command_fetch,
    }
    try:
        return int(handlers[args.command](args))
    except Exception as exc:
        print(f"错误: {exc}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
