# -*- coding: utf-8 -*-
"""PyInstaller spec：把 OpenOrdersNext 主应用打成 onedir exe 包。

在仓库根目录执行（流水线 build job）：
    python -m PyInstaller --noconfirm deploy/pyinstaller/OpenOrdersNext.spec
路径全部相对 spec 所在目录推导，不依赖当前工作目录。
"""
import os

from PyInstaller.utils.hooks import collect_all

# MetaTrader5 是「__init__.py + _core.pyd」的原生包，只写 hiddenimports
# 时 _core.pyd 可能没被收进产物，导致冻结后 import 失败；
# collect_all 强制把它的子模块/二进制/数据整包收齐。
_mt5_datas, _mt5_binaries, _mt5_hiddenimports = collect_all("MetaTrader5")

# numpy 同理：_core.pyd 依赖 numpy 的 C 扩展与 numpy.libs 里的
# OpenBLAS DLL，漏收会报「numpy._core.multiarray failed to import」。
_np_datas, _np_binaries, _np_hiddenimports = collect_all("numpy")

# tzdata 同理:Windows 没有系统时区库,zoneinfo 全靠这个包;
# 漏收会让 log_retention 模块级的 ZoneInfo("Asia/Shanghai")
# 在启动时抛 ZoneInfoNotFoundError,整个应用起不来。
_tz_datas, _tz_binaries, _tz_hiddenimports = collect_all("tzdata")

SPEC_DIR = os.path.abspath(SPECPATH)
REPO_ROOT = os.path.abspath(os.path.join(SPEC_DIR, "..", "..", "..", ".."))
APP_ROOT = os.path.join(REPO_ROOT, "Other", "OpenOrdersNext", "app")
LAUNCHER = os.path.join(SPEC_DIR, "launcher_app.py")
STATIC_DIR = os.path.join(APP_ROOT, "openorders", "web", "static")

a = Analysis(
    [LAUNCHER],
    pathex=[APP_ROOT],
    binaries=_mt5_binaries + _np_binaries + _tz_binaries,
    datas=[(STATIC_DIR, os.path.join("openorders", "web", "static"))] + _mt5_datas + _np_datas + _tz_datas,
    hiddenimports=[
        "uvicorn.protocols.http.auto",
        "uvicorn.protocols.websockets.auto",
        "uvicorn.loops.auto",
        "MetaTrader5",
    ] + _mt5_hiddenimports + _np_hiddenimports + _tz_hiddenimports,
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
