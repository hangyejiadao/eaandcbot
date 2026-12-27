# -*- coding: utf-8 -*-
"""PyInstaller spec：把 OpenOrdersNext 与内嵌 TradeX 合并打成单个 onedir exe 包。

在仓库根目录执行（流水线 build job）：
    python -m PyInstaller --noconfirm Other/OpenOrdersNext/deploy/pyinstaller/OpenOrdersNext.spec
路径全部相对 spec 所在目录推导，不依赖当前工作目录。
TradeX 源码由流水线 checkout 到仓库根的 tradex-source 目录（也可用环境变量
TRADEX_SOURCE_DIR 覆盖）；其 hub 目录按原相对路径打入包内 tradex_hub/，
由 openorders.infrastructure.tradex_engine 进程内直接加载，不再生成独立
TradeXHub.exe。可写数据统一走 TRADEX_DATA（安装脚本指向 InstallRoot\\data\\tradex）。
"""
import glob
import os

from PyInstaller.utils.hooks import collect_all

# MetaTrader5 是「__init__.py + _core.pyd」的原生包，只写 hiddenimports
# 时 _core.pyd 可能没被收进产物，导致冻结后 import 失败；
# collect_all 强制把它的子模块/二进制/数据整包收齐。
_mt5_datas, _mt5_binaries, _mt5_hiddenimports = collect_all("MetaTrader5")

# numpy 同理：_core.pyd 及 TradeX 订单流依赖 numpy 的 C 扩展与 numpy.libs
# 里的 OpenBLAS DLL，漏收会报「numpy._core.multiarray failed to import」。
_np_datas, _np_binaries, _np_hiddenimports = collect_all("numpy")

# tzdata 同理:Windows 没有系统时区库,zoneinfo 全靠这个包;
# 漏收会让 log_retention 模块级的 ZoneInfo("Asia/Shanghai")
# 在启动时抛 ZoneInfoNotFoundError,整个应用起不来。
_tz_datas, _tz_binaries, _tz_hiddenimports = collect_all("tzdata")

# TradeX 订单流（orderflow / orderflow_trades / orderflow_api）依赖
# pandas + pyarrow（parquet 读写），其中 pyarrow 含原生 DLL 与 Cython
# 扩展；由于 tradex_hub/*.py 以数据文件形式打入并在运行期加载，这里显式
# 收集 pyarrow/pandas（过滤掉 tests 目录以控体积）。
def _collect_trimmed(pkg: str):
    datas, binaries, hiddenimports = collect_all(pkg)
    def _is_test(path_str: str) -> bool:
        norm = path_str.replace("\\", "/").lower()
        return "/tests/" in norm or norm.endswith("/tests")
    datas = [(src, dst) for src, dst in datas if not _is_test(src) and not _is_test(dst)]
    binaries = [(src, dst) for src, dst in binaries if not _is_test(src) and not _is_test(dst)]
    hiddenimports = [m for m in hiddenimports if ".tests" not in m and not m.endswith(".tests")]
    return datas, binaries, hiddenimports

_pd_datas, _pd_binaries, _pd_hiddenimports = _collect_trimmed("pandas")
_pa_datas, _pa_binaries, _pa_hiddenimports = _collect_trimmed("pyarrow")

SPEC_DIR = os.path.abspath(SPECPATH)
REPO_ROOT = os.path.abspath(os.path.join(SPEC_DIR, "..", "..", "..", ".."))
APP_ROOT = os.path.join(REPO_ROOT, "Other", "OpenOrdersNext", "app")
LAUNCHER = os.path.join(SPEC_DIR, "launcher_app.py")
STATIC_DIR = os.path.join(APP_ROOT, "openorders", "web", "static")
TRADEX_SOURCE = os.path.abspath(
    os.environ.get("TRADEX_SOURCE_DIR") or os.path.join(REPO_ROOT, "tradex-source")
)
TRADEX_HUB = os.path.join(TRADEX_SOURCE, "hub")
CHANLUN_SOURCE = os.path.abspath(
    os.environ.get("CHANLUN_SOURCE_DIR") or os.path.join(APP_ROOT, "chanlun_engine")
)

# Pine 引擎升级(2026-12-01 拍板,随发版生效):上游 TradeX 的
# build/package.json 锁着 @luxalgo/vela-pinets 0.2.18 / pinets
# 0.12.1,落后于最新版(0.3.5 / 0.13.1,新版含转译与性能修复)。
# 打包前在 checkout 的 build 目录里升版本重打 hub/vela.bundle.js;
# CI 缓存命中时通过 TRADEX_SKIP_PINE_UPGRADE=1 直接复用缓存产物;
# node/npm 缺失或构建失败只打告警、回退上游自带包,绝不拖垮发版。
_PINE_UPGRADE = {"@luxalgo/vela-pinets": "0.3.5", "pinets": "0.13.1"}


def _pine_log(msg: str) -> None:
    """打包日志只许 ASCII，避免 Windows runner cp1252 控制台抛 UnicodeEncodeError。"""
    try:
        print(msg.encode("ascii", "backslashreplace").decode("ascii"), flush=True)
    except Exception:
        pass


def _upgrade_pine_bundle() -> None:
    import json
    import shutil
    import subprocess

    hub_bundle = os.path.join(TRADEX_HUB, "vela.bundle.js")
    cache_bundle = (os.environ.get("TRADEX_PINE_CACHE_FILE") or "").strip()
    if cache_bundle and os.path.isfile(cache_bundle):
        shutil.copy2(cache_bundle, hub_bundle)
        _pine_log("[pine-upgrade] restored cached vela.bundle.js from %s" % cache_bundle)
        return
    if os.environ.get("TRADEX_SKIP_PINE_UPGRADE", "0") == "1":
        _pine_log("[pine-upgrade] skipped via TRADEX_SKIP_PINE_UPGRADE=1")
        return
    build_dir = os.path.join(TRADEX_SOURCE, "build")
    pkg_path = os.path.join(build_dir, "package.json")
    if not shutil.which("node") or not shutil.which("npm"):
        _pine_log("[pine-upgrade] node/npm unavailable, skipped")
        return
    if not os.path.isfile(pkg_path):
        _pine_log("[pine-upgrade] tradex-source/build missing, skipped")
        return
    try:
        with open(pkg_path, encoding="utf-8") as fh:
            pkg = json.load(fh)
        pkg.setdefault("dependencies", {}).update(_PINE_UPGRADE)
        with open(pkg_path, "w", encoding="utf-8") as fh:
            json.dump(pkg, fh, indent=2)
        subprocess.run(
            "npm install --no-audit --no-fund",
            cwd=build_dir,
            shell=True,
            check=True,
            timeout=900,
        )
        subprocess.run(
            "npm run build",
            cwd=build_dir,
            shell=True,
            check=True,
            timeout=600,
        )
        if cache_bundle and os.path.isfile(hub_bundle):
            os.makedirs(os.path.dirname(os.path.abspath(cache_bundle)), exist_ok=True)
            shutil.copy2(hub_bundle, cache_bundle)
        _pine_log("[pine-upgrade] vela.bundle.js rebuilt with %s" % _PINE_UPGRADE)
    except Exception as exc:
        _pine_log(
            "[pine-upgrade] upgrade failed, keeping upstream bundle: %r" % exc
        )


_tradex_datas = []
if os.path.isfile(os.path.join(TRADEX_HUB, "server.py")):
    _upgrade_pine_bundle()
    for path in glob.glob(os.path.join(TRADEX_HUB, "**", "*"), recursive=True):
        if not os.path.isfile(path):
            continue
        rel = os.path.relpath(path, TRADEX_HUB)
        parts = rel.split(os.sep)
        if parts[0] in ("tests", "logs", "__pycache__", "user_data", ".cache"):
            continue
        if "__pycache__" in parts or rel.endswith(".pyc") or rel.startswith("arm_"):
            continue
        rel_dir = os.path.dirname(rel)
        dest_dir = os.path.join("tradex_hub", rel_dir) if rel_dir else "tradex_hub"
        _tradex_datas.append((path, dest_dir))
    _pine_log("[tradex-bundle] collected %d files from %s" % (len(_tradex_datas), TRADEX_HUB))
elif os.environ.get("ALLOW_NO_TRADEX", "0") != "1":
    raise SystemExit(
        "tradex-source/hub/server.py not found at %s (set TRADEX_SOURCE_DIR or ALLOW_NO_TRADEX=1)"
        % TRADEX_HUB
    )

_chanlun_datas = []
if (
    os.path.isfile(os.path.join(CHANLUN_SOURCE, "engine", "product_adapter.py"))
    and os.path.isfile(os.path.join(CHANLUN_SOURCE, "index.html"))
):
    for path in glob.glob(os.path.join(CHANLUN_SOURCE, "**", "*"), recursive=True):
        if not os.path.isfile(path):
            continue
        rel = os.path.relpath(path, CHANLUN_SOURCE)
        parts = rel.split(os.sep)
        if parts[0] in ("tests", "website", "__pycache__", ".git"):
            continue
        if len(parts) >= 2 and parts[0] == "vendor" and parts[1] == "pyodide":
            continue
        if "__pycache__" in parts or rel.endswith(".pyc") or os.path.basename(rel).startswith("."):
            continue
        rel_dir = os.path.dirname(rel)
        dest_dir = os.path.join("chanlun_engine", rel_dir) if rel_dir else "chanlun_engine"
        _chanlun_datas.append((path, dest_dir))
    _pine_log("[chanlun-bundle] collected %d files from %s" % (len(_chanlun_datas), CHANLUN_SOURCE))
elif os.environ.get("ALLOW_NO_CHANLUN", "0") != "1":
    raise SystemExit(
        "chanlun_engine/engine/product_adapter.py not found at %s (set CHANLUN_SOURCE_DIR or ALLOW_NO_CHANLUN=1)"
        % CHANLUN_SOURCE
    )

a = Analysis(
    [LAUNCHER],
    pathex=[APP_ROOT],
    binaries=_mt5_binaries + _np_binaries + _tz_binaries + _pd_binaries + _pa_binaries,
    datas=(
        [(STATIC_DIR, os.path.join("openorders", "web", "static"))]
        + _tradex_datas
        + _chanlun_datas
        + _mt5_datas
        + _np_datas
        + _tz_datas
        + _pd_datas
        + _pa_datas
    ),
    hiddenimports=[
        "uvicorn.protocols.http.auto",
        "uvicorn.protocols.websockets.auto",
        "uvicorn.loops.auto",
        "MetaTrader5",
        "websockets",
        "websockets.sync",
        "websockets.sync.client",
    ]
    + _mt5_hiddenimports
    + _np_hiddenimports
    + _tz_hiddenimports
    + _pd_hiddenimports
    + _pa_hiddenimports,
    hookspath=[],
    hooksconfig={},
    runtime_hooks=[],
    excludes=[],
    noarchive=False,
)
pyz = PYZ(a.pure)

exe = EXE(
    pyz,
    a.scripts,
    [],
    exclude_binaries=True,
    name="OpenOrdersNext",
    debug=False,
    bootloader_ignore_signals=False,
    strip=False,
    upx=False,
    console=True,
)
coll = COLLECT(
    exe,
    a.binaries,
    a.datas,
    strip=False,
    upx=False,
    name="OpenOrdersNext",
)
