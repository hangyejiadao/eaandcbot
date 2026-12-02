# -*- coding: utf-8 -*-
"""
订单截图图床上传(应用服务,复刻老 TradeOrderScreenshotWorker /
TradeOrderScreenshotService / GitHubImageUploader /
GiteeImageUploader,并按用户 2026-12-01 要求前置):

主路径是**下单时同步上传**:EA 回传截图路径后、订单记录落库
之前,先把截图压缩并上传图床(GitHub / Gitee 的 Contents
API),记录直接带着公开地址保存,**上传成功即删除本地文件**
(不删会把服务器磁盘堆满)。同步上传在 EA 已执行完交易之后,
不拖慢成交,只让下单接口的返回多等几秒(三张图并发上传)。
后台每 30 秒分页扫描是兜底:同步时失败、未配置后补配、以及
历史存量记录,都由它补传,口径与同步路径一致。
单张失败只记日志(同一文件一小时内不重复刷日志),下一轮重试;
图床未配置(令牌或仓库为空)时跳过,不动本地文件。

配置存 sidecar(image_bed_* 键,页面在「系统 → 图床配置」);
sidecar 没配时回退读老系统留在 C:/Apps/OpenOrders/ 的
appsettings.json / appsettings.Production.json 里的
ImageBed / GitHubImage / GiteeImage 段,免得重录令牌。

与老系统的差异:老系统用 Magick.NET 做无损压缩,这里用标准
库重压 PNG 的 IDAT(zlib 9 级、只取更小的结果,像素不变):
同步路径张张都压,兜底扫描只压超过 900KB 的;JPEG/GIF/WebP
原样上传。GitHub Contents API 单文件上限 1MB,重压后仍超限
的会上传失败并在日志里留下记录、下一轮继续重试。
"""

from __future__ import annotations

import base64
import json
import os
import struct
import time
import uuid
import zlib
from pathlib import Path
from urllib.parse import quote

import httpx

from ..infrastructure.persistence import ef, sidecar

_TF_KEYS = {
    "M1", "M2", "M3", "M4", "M5", "M6", "M10", "M12", "M15", "M20",
    "M30", "H1", "H2", "H3", "H4", "H6", "H8", "H12", "D1", "W1",
    "MN1",
}
_SCAN_INTERVAL = 30.0
_PAGE_SIZE = 50
_LOG_COOLDOWN = 3600.0
_UA = {"User-Agent": "OpenOrders/1.0"}
_fail_logged: dict = {}


# ---------------- 配置 ----------------

def _default_branch(provider: str) -> str:
    return "master" if (provider or "").strip().lower() == "gitee" \
        else "main"


def load_config() -> dict:
    """图床配置:sidecar 优先,老系统 appsettings 兜底。
    返回 {provider, repository, branch, token, source}。"""
    provider = sidecar.get_setting("image_bed_provider", "").strip()
    repository = sidecar.get_setting(
        "image_bed_repository", "").strip()
    branch = sidecar.get_setting("image_bed_branch", "").strip()
    token = sidecar.get_setting("image_bed_token", "").strip()
    if repository and token:
        return {"provider": provider or "GitHub",
                "repository": repository,
                "branch": branch or _default_branch(provider),
                "token": token, "source": "sidecar"}
    legacy = _legacy_appsettings_config()
    if legacy is not None:
        return legacy
    return {"provider": provider or "GitHub",
            "repository": repository,
            "branch": branch or _default_branch(provider),
            "token": token, "source": ""}


def save_config(provider: str, repository: str, branch: str,
                token) -> None:
    """保存图床配置到 sidecar;token 为 None 表示不修改令牌。"""
    sidecar.set_setting("image_bed_provider", provider)
    sidecar.set_setting("image_bed_repository", repository)
    sidecar.set_setting("image_bed_branch", branch)
    if token:
        sidecar.set_setting("image_bed_token", token)


def is_configured(config: dict) -> bool:
    return bool(config.get("repository") and config.get("token"))


def _legacy_appsettings_config() -> dict | None:
    """读老 .NET 系统留在 C:/Apps/OpenOrders/ 的 appsettings:
    Production 覆盖 base(同 .NET 配置口径)。文件不在或没配
    图床时返回 None。令牌只读入内存,不落任何新存储。"""
    base_dir = Path("C:/Apps/OpenOrders")
    merged: dict = {}
    for name in ("appsettings.json", "appsettings.Production.json"):
        try:
            data = json.loads((base_dir / name).read_text(
                encoding="utf-8-sig"))
        except Exception:
            continue
        if isinstance(data, dict):
            for key, value in data.items():
                if isinstance(value, dict) and isinstance(
                        merged.get(key), dict):
                    merged[key] = {**merged[key], **value}
                else:
                    merged[key] = value
    if not merged:
        return None
    provider = str((merged.get("ImageBed") or {}).get(
        "Provider") or "GitHub").strip()
    section = merged.get(
        "GiteeImage" if provider.lower() == "gitee"
        else "GitHubImage") or {}
    repository = str(section.get("Repository") or "").strip()
    token = str(section.get("Token") or "").strip()
    if not repository or not token:
        return None
    branch = str(section.get("Branch") or "").strip()
    return {"provider": provider, "repository": repository,
            "branch": branch or _default_branch(provider),
            "token": token, "source": "legacy_appsettings"}


# ---------------- 图片处理 ----------------

def _detect_format(data: bytes):
    if data.startswith(b"\x89PNG\r\n\x1a\n"):
        return "png"
    if data.startswith(b"\xff\xd8\xff"):
        return "jpeg"
    if data[:6] in (b"GIF87a", b"GIF89a"):
        return "gif"
    if len(data) > 12 and data[:4] == b"RIFF" \
            and data[8:12] == b"WEBP":
        return "webp"
    return None


def _chunk(ctype: bytes, body: bytes) -> bytes:
    return (struct.pack(">I", len(body)) + ctype + body
            + struct.pack(">I",
                          zlib.crc32(ctype + body) & 0xFFFFFFFF))


def _png_recompress(data: bytes, force: bool = False) -> bytes:
    """PNG 无损重压(标准库):合并 IDAT、zlib 9 级重压;只在
    结果更小时返回,任何异常返回原图。force 时不限大小都试
    (下单同步路径张张都压缩),否则只处理超过 900KB 的。"""
    try:
        if _detect_format(data) != "png":
            return data
        if not force and len(data) <= 900_000:
            return data
        idat = bytearray()
        pos = 8
        while pos + 8 <= len(data):
            length = struct.unpack(">I", data[pos:pos + 4])[0]
            if data[pos + 4:pos + 8] == b"IDAT":
                idat.extend(data[pos + 8:pos + 8 + length])
            pos += 12 + length
        packed = zlib.compress(zlib.decompress(bytes(idat)), 9)
        out = bytearray(data[:8])
        written = False
        pos = 8
        while pos + 8 <= len(data):
            length = struct.unpack(">I", data[pos:pos + 4])[0]
            ctype = data[pos + 4:pos + 8]
            body = data[pos + 8:pos + 8 + length]
            if ctype == b"IDAT":
                if not written:
                    out += _chunk(b"IDAT", packed)
                    written = True
            else:
                out += _chunk(ctype, body)
            pos += 12 + length
            if ctype == b"IEND":
                break
        result = bytes(out)
        return result if len(result) < len(data) else data
    except Exception:
        return data


# ---------------- 上传 ----------------

def _escape_path(path: str) -> str:
    return "/".join(quote(seg, safe="") for seg in path.split("/"))


def upload_bytes(config: dict, data: bytes, filename: str,
                 force_compress: bool = False) -> str:
    """上传一张图,返回公开地址;失败抛 RuntimeError(不含令牌)。"""
    if _detect_format(data) is None:
        raise RuntimeError("图片内容损坏或格式不受支持")
    payload = _png_recompress(data, force=force_compress)
    provider = (config.get("provider") or "GitHub").strip().lower()
    repository = config["repository"].strip()
    branch = config.get("branch") or _default_branch(provider)
    escaped = _escape_path(filename)
    content = base64.b64encode(payload).decode("ascii")
    if provider == "gitee":
        resp = httpx.post(
            f"https://gitee.com/api/v5/repos/{repository}"
            f"/contents/{escaped}",
            json={"access_token": config["token"],
                  "message": f"Add image {filename}",
                  "content": content, "branch": branch},
            headers=_UA, timeout=60)
        if resp.status_code >= 300:
            raise RuntimeError(
                f"Gitee 图片上传失败:HTTP {resp.status_code},"
                "请检查仓库、分支及私人令牌的仓库写入权限")
        try:
            url = resp.json()["content"]["download_url"]
            if url:
                return str(url)
        except Exception:
            pass
        return (f"https://raw.gitee.com/{repository}/"
                f"{quote(branch, safe='')}/{escaped}")
    resp = httpx.put(
        f"https://api.github.com/repos/{repository}"
        f"/contents/{escaped}",
        json={"message": f"Add image {filename}",
              "content": content, "branch": branch},
        headers={**_UA,
                 "Authorization": f"Bearer {config['token']}",
                 "Accept": "application/vnd.github+json"},
        timeout=60)
    if resp.status_code >= 300:
        raise RuntimeError(
            f"GitHub 图片上传失败:HTTP {resp.status_code},"
            "请检查仓库、分支及令牌的 Contents 写入权限")
    return (f"https://raw.githubusercontent.com/{repository}/"
            f"{quote(branch, safe='')}/{escaped}")


def upload_paths_now(log, paths: dict) -> dict:
    """下单同步路径:记录落库前把截图压缩上传,返回 {周期: 地址}。
    三张并发传;单张失败不带地址返回(本地文件保留,兜底扫描会
    补传);图床未配置或整体异常返回空字典,绝不拖垮下单留档。"""
    if not paths:
        return {}
    try:
        config = load_config()
        if not is_configured(config):
            return {}
        date_part = time.strftime("%Y%m%d")

        def _one(item):
            tf, path = item
            target = Path(path)
            if not target.is_file():
                return tf, None
            filename = (f"trade-charts/{date_part}/"
                        f"{uuid.uuid4().hex}"
                        f"{target.suffix.lower() or '.png'}")
            url = upload_bytes(config, target.read_bytes(),
                               filename, force_compress=True)
            _delete_local(log, path)
            return tf, url

        urls: dict = {}
        from concurrent.futures import ThreadPoolExecutor
        with ThreadPoolExecutor(max_workers=3) as pool:
            for tf, url in pool.map(
                    lambda item: _guarded(log, item, _one),
                    paths.items()):
                if url:
                    urls[tf] = url
        return urls
    except Exception as e:
        log(f"订单截图同步上传失败(记录将先落库,后台补传):{e}",
            "error")
        return {}


def _guarded(log, item, fn):
    tf, path = item
    try:
        return fn(item)
    except Exception as e:
        _log_throttled(
            log, f"fail-now:{tf}:{path}",
            f"订单截图同步上传失败,周期={tf}:{e}", "error")
        return tf, None


# ---------------- 记录处理 ----------------

def _read_map(text) -> dict:
    try:
        data = json.loads(text or "{}")
    except ValueError:
        return {}
    if not isinstance(data, dict):
        return {}
    return {str(k).strip().upper(): str(v).strip()
            for k, v in data.items()
            if isinstance(v, str) and str(v).strip()}


def _extract_paths(response: str) -> dict:
    """同 web.app 的 EA 应答截图路径提取口径(老 ExtractPaths)。"""
    paths: dict = {}
    for item in (response or "").split(";"):
        item = item.strip()
        sep = item.find("=")
        if sep <= 0 or sep == len(item) - 1:
            continue
        key = item[:sep].strip().upper()
        if key == "SCREENSHOTPATH":
            key = "H1"
        elif key.startswith("SCREENSHOT"):
            key = key[len("SCREENSHOT"):]
        if key in _TF_KEYS:
            paths[key] = item[sep + 1:].strip()
    return paths


def _paths_of(row) -> dict:
    """合并老 GetPaths 三个来源:EaResponse 提取、单张旧字段、
    ChartScreenshotPathsJson(优先级最高)。只留周期键。"""
    paths = _extract_paths(row["EaResponse"])
    single = (row["ScreenshotPath"] or "").strip()
    if single and single not in paths.values():
        paths.setdefault("H1", single)
    paths.update(_read_map(row["ChartScreenshotPathsJson"]))
    return {k: v for k, v in paths.items() if k in _TF_KEYS}


def _legacy_tf(row, paths: dict) -> str:
    single = (row["ScreenshotPath"] or "").strip()
    for key, value in paths.items():
        if value == single and single:
            return key
    return next(iter(paths), "H1")


def _urls_of(row, paths: dict) -> dict:
    urls = _read_map(row["ChartScreenshotUrlsJson"])
    single = (row["ScreenshotUrl"] or "").strip()
    if single and single not in urls.values():
        urls.setdefault(_legacy_tf(row, paths), single)
    return urls


def _log_throttled(log, key: str, message: str,
                   level: str = "warn") -> None:
    now = time.monotonic()
    if now - _fail_logged.get(key, 0.0) < _LOG_COOLDOWN:
        return
    _fail_logged[key] = now
    log(message, level)


def _delete_local(log, path: str) -> None:
    try:
        os.remove(path)
    except FileNotFoundError:
        pass
    except Exception as e:
        log(f"订单截图本地文件删除失败:{path}:{e}", "warn")


def upload_missing(connect, log, config: dict, row) -> int:
    """逐张补传一条记录缺失的截图:URL 存回库后立即删本地。"""
    paths = _paths_of(row)
    if not paths:
        return 0
    urls = _urls_of(row, paths)
    uploaded = 0
    created = ef.parse_dt(row["CreatedUtc"])
    date_part = created.strftime("%Y%m%d") if created else "unknown"
    for tf, path in paths.items():
        if tf in urls:
            continue
        target = Path(path)
        if not target.is_file():
            _log_throttled(
                log, f"missing:{row['Id']}:{tf}:{path}",
                f"订单截图本地文件不存在,记录={row['Id']},"
                f"周期={tf},路径={path}")
            continue
        try:
            data = target.read_bytes()
            filename = (f"trade-charts/{date_part}/{row['Id']}/"
                        f"{uuid.uuid4().hex}"
                        f"{target.suffix.lower() or '.png'}")
            url = upload_bytes(config, data, filename)
        except Exception as e:
            _log_throttled(
                log, f"fail:{row['Id']}:{tf}:{path}",
                f"订单截图上传失败,记录={row['Id']},周期={tf}:{e}",
                "error")
            continue
        urls[tf] = url
        conn = connect()
        try:
            conn.execute(
                "UPDATE TradeOrderRecords SET"
                " ChartScreenshotUrlsJson=?,"
                " ChartScreenshotPathsJson=?, ScreenshotUrl=?"
                " WHERE Id=?",
                (json.dumps(urls, ensure_ascii=False),
                 json.dumps(paths, ensure_ascii=False),
                 urls.get(_legacy_tf(row, paths)), row["Id"]))
            conn.commit()
        finally:
            conn.close()
        _delete_local(log, path)
        uploaded += 1
    return uploaded


def scan_once(connect, log) -> None:
    config = load_config()
    if not is_configured(config):
        return
    last_id = 0
    while True:
        conn = connect()
        try:
            rows = conn.execute(
                "SELECT * FROM TradeOrderRecords WHERE Id > ?"
                " AND (ScreenshotPath IS NOT NULL"
                " OR ChartScreenshotPathsJson <> '{}'"
                " OR EaResponse LIKE '%Screenshot%')"
                " ORDER BY Id LIMIT ?",
                (last_id, _PAGE_SIZE)).fetchall()
        finally:
            conn.close()
        if not rows:
            return
        for row in rows:
            upload_missing(connect, log, config, row)
            last_id = row["Id"]


def run_loop(connect, log, interval: float = _SCAN_INTERVAL) -> None:
    """宿主守护线程:每 30 秒扫一轮(同老 Worker 节奏)。"""
    while True:
        try:
            scan_once(connect, log)
        except Exception as e:
            log(f"订单截图补传扫描失败:{e}", "error")
        time.sleep(interval)
