# -*- coding: utf-8 -*-
"""PyInstaller spec：把 OpenOrdersNext 主应用打成 onedir exe 包。

在仓库根目录执行（流水线 build job）：
    python -m PyInstaller --noconfirm deploy/pyinstaller/OpenOrdersNext.spec
路径全部相对 spec 所在目录推导，不依赖当前工作目录。
"""
import os

SPEC_DIR = os.path.abspath(SPECPATH)
REPO_ROOT = os.path.abspath(os.path.join(SPEC_DIR, "..", "..", "..", ".."))
APP_ROOT = os.path.join(REPO_ROOT, "Other", "OpenOrdersNext", "app")
LAUNCHER = os.path.join(SPEC_DIR, "launcher_app.py")
STATIC_DIR = os.path.join(APP_ROOT, "openorders", "web", "static")

a = Analysis(
    [LAUNCHER],
    pathex=[APP_ROOT],
    binaries=[],
    datas=[(STATIC_DIR, os.path.join("openorders", "web", "static"))],
    hiddenimports=[
        "uvicorn.protocols.http.auto",
        "uvicorn.protocols.websockets.auto",
        "uvicorn.loops.auto",
        "MetaTrader5",
    ],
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
