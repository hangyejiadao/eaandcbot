# -*- coding: utf-8 -*-
"""PyInstaller spec：把 TradeX hub 打成 onedir exe 包。

hub 的静态资源（html/js/vendor/web 等非 .py 文件）按 hub 根目录的
相对路径放进包根，server.py 用 HERE=dirname(__file__) 定位，
冻结后 HERE 指向包内目录，读取口径不变。可写数据走 TRADEX_DATA
环境变量（安装脚本指向 InstallRoot\\data\\tradex），不写包内。
TradeX 源码由流水线 checkout 到仓库根的 tradex-source 目录。
"""
import glob
import os

from PyInstaller.utils.hooks import collect_all

# 与主应用同一口径：MetaTrader5 与 numpy 都是原生包，整包收齐，
# 避免冻结后 import 时缺 _core.pyd 或 numpy.libs 的 DLL。
_mt5_datas, _mt5_binaries, _mt5_hiddenimports = collect_all("MetaTrader5")
_np_datas, _np_binaries, _np_hiddenimports = collect_all("numpy")

SPEC_DIR = os.path.abspath(SPECPATH)
REPO_ROOT = os.path.abspath(os.path.join(SPEC_DIR, "..", "..", "..", ".."))
HUB = os.path.join(REPO_ROOT, "tradex-source", "hub")

datas = []
for path in glob.glob(os.path.join(HUB, "**", "*"), recursive=True):
    if not os.path.isfile(path):
        continue
    rel = os.path.relpath(path, HUB)
    parts = rel.split(os.sep)
    if parts[0] in ("tests", "logs", "__pycache__", "user_data"):
        continue
    if rel.endswith((".py", ".pyc")) or rel.startswith("arm_"):
        continue
    datas.append((path, os.path.dirname(rel) or "."))

a = Analysis(
    [os.path.join(HUB, "server.py")],
    pathex=[HUB],
    binaries=_mt5_binaries + _np_binaries,
    datas=datas + _mt5_datas + _np_datas,
    hiddenimports=["MetaTrader5", "websockets"] + _mt5_hiddenimports + _np_hiddenimports,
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
    name="TradeXHub",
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
    name="TradeXHub",
)
