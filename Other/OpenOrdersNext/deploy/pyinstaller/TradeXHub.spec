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


# Pine 引擎升级(2026-12-01 拍板,随发版生效):上游 TradeX 的
# build/package.json 锁着 @luxalgo/vela-pinets 0.2.18 / pinets
# 0.12.1,落后于最新版(0.3.5 / 0.13.1,新版含转译与性能修复)。
# 打包前在 checkout 的 build 目录里升版本重打 hub/vela.bundle.js;
# node/npm 缺失或构建失败只打告警、回退上游自带包,绝不让这个
# 可选升级拖垮发版。以后再升版本改下面两个常量即可。
_PINE_UPGRADE = {"@luxalgo/vela-pinets": "0.3.5", "pinets": "0.13.1"}


def _pine_log(msg: str) -> None:
    """打包日志只许 ASCII:Windows runner 控制台多为 cp1252,print
    中文会抛 UnicodeEncodeError 并连锁打断整个构建(2026-12-01
    #74 实测:升级本身成功,成功提示打印时崩了、回退提示跟着崩,
    PyInstaller 直接退出)。这里强制转 ASCII 且吞掉打印异常。"""
    try:
        print(msg.encode("ascii", "backslashreplace").decode("ascii"),
              flush=True)
    except Exception:
        pass


def _upgrade_pine_bundle() -> None:
    import json
    import shutil
    import subprocess

    build_dir = os.path.join(REPO_ROOT, "tradex-source", "build")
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
        subprocess.run("npm install --no-audit --no-fund",
                       cwd=build_dir, shell=True, check=True,
                       timeout=900)
        subprocess.run("npm run build", cwd=build_dir, shell=True,
                       check=True, timeout=600)
        _pine_log("[pine-upgrade] vela.bundle.js rebuilt with %s"
                  % _PINE_UPGRADE)
    except Exception as exc:  # upgrade is optional: keep upstream bundle
        _pine_log("[pine-upgrade] upgrade failed, keeping upstream "
                  "bundle: %r" % exc)


_upgrade_pine_bundle()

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
