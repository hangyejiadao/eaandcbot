# -*- coding: utf-8 -*-
"""
AI 对话附件(应用服务,对应 .NET 版 AiChatAttachmentService):

  - 上传先暂存(staging),发送消息时认领并写入旧库
    AiMessageAttachments 表(Id/AiMessageId/FileName/ContentType/
    Size/StoragePath/ExtractedText/CreatedUtc,与 .NET 实体同构);
  - 文件内容存数据目录下的 ai_attachments/,StoragePath 存相对
    文件名;.NET 侧读不了这些新文件(它的附件根目录口径不同),
    但表结构与元数据口径一致;
  - 类型按文件头魔数识别(图片 png/jpg/gif/webp、pdf),txt/md 按
    扩展名;文本类提取正文(上限 20000 字符,同 .NET),图片走
    多模态消息,PDF 只落档不提取(同 .NET);
  - 体积上限:JSON+base64 传输口径下单文件 10 MB、每条消息
    最多 5 个(.NET 是 multipart 500 MB,新系统传输方式不同,
    上限随之收紧,差异已在 BATCH3_NOTES 注明)。
"""

from __future__ import annotations

import base64
import json
import os
import uuid
from pathlib import Path

from ..infrastructure.persistence import db, ef
from .errors import ServiceError

MAX_FILE_BYTES = 10 * 1024 * 1024
MAX_PER_MESSAGE = 5
_MAX_TEXT_CHARS = 20000

_IMAGE_TYPES = {"image/png": ".png", "image/jpeg": ".jpg",
                "image/gif": ".gif", "image/webp": ".webp"}


def _root() -> Path:
    configured = os.environ.get("OPENORDERS_ATTACHMENTS_DIR", "")
    if configured:
        return Path(configured)
    return Path(db.db_path()).parent / "ai_attachments"


def _staging_dir() -> Path:
    path = _root() / "staging"
    path.mkdir(parents=True, exist_ok=True)
    return path


def _detect(file_name: str, data: bytes):
    """按魔数/扩展名识别类型,返回 (content_type, ext, kind)。"""
    if data.startswith(b"\x89PNG\r\n\x1a\n"):
        return "image/png", ".png", "image"
    if data.startswith(b"\xff\xd8\xff"):
        return "image/jpeg", ".jpg", "image"
    if data.startswith((b"GIF87a", b"GIF89a")):
        return "image/gif", ".gif", "image"
    if data[:4] == b"RIFF" and data[8:12] == b"WEBP":
        return "image/webp", ".webp", "image"
    if data.startswith(b"%PDF"):
        return "application/pdf", ".pdf", "pdf"
    ext = Path(file_name or "").suffix.lower()
    if ext in (".txt", ".md", ".markdown"):
        try:
            data.decode("utf-8")
        except UnicodeDecodeError:
            return None
        return ("text/markdown" if ext in (".md", ".markdown")
                else "text/plain"), ext, "text"
    return None


def _extract_text(data: bytes) -> str:
    text = data.decode("utf-8", "replace")
    return text[:_MAX_TEXT_CHARS]


def stage(file_name: str, data: bytes) -> dict:
    """暂存一个上传文件,返回前端凭以认领的描述符。"""
    if not data:
        raise ServiceError("附件内容为空", 400)
    if len(data) > MAX_FILE_BYTES:
        raise ServiceError(
            f"附件不能超过 {MAX_FILE_BYTES // 1024 // 1024} MB", 413)
    detected = _detect(file_name, data)
    if detected is None:
        raise ServiceError(
            "不支持的附件类型:仅支持图片(png/jpg/gif/webp)、"
            "PDF、txt/md 文本", 400)
    content_type, ext, kind = detected
    staged_id = uuid.uuid4().hex
    staging = _staging_dir()
    (staging / f"{staged_id}{ext}").write_bytes(data)
    meta = {"staged_id": staged_id,
            "file_name": (file_name or f"附件{ext}")[:200],
            "content_type": content_type, "size": len(data),
            "is_image": kind == "image", "kind": kind, "ext": ext,
            "extracted_text": _extract_text(data) if kind == "text"
            else ""}
    (staging / f"{staged_id}.json").write_text(
        json.dumps(meta, ensure_ascii=False), encoding="utf-8")
    return {k: meta[k] for k in
            ("staged_id", "file_name", "content_type", "size",
             "is_image")}


def load_staged(staged_id: str) -> dict | None:
    """读暂存附件的元数据(带文件路径与图片 base64,供组装消息)。"""
    if not staged_id or not all(
            c in "0123456789abcdef" for c in staged_id):
        return None
    staging = _staging_dir()
    meta_file = staging / f"{staged_id}.json"
    if not meta_file.exists():
        return None
    meta = json.loads(meta_file.read_text(encoding="utf-8"))
    path = staging / f"{staged_id}{meta['ext']}"
    if not path.exists():
        return None
    meta["path"] = path
    if meta["is_image"]:
        meta["data_url"] = (
            f"data:{meta['content_type']};base64,"
            + base64.b64encode(path.read_bytes()).decode("ascii"))
    return meta


def claim(conn, message_id: int, staged_list: list[dict]) -> list[dict]:
    """把暂存附件正式落档:文件移入附件根目录 + 写 AiMessageAttachments。"""
    root = _root()
    root.mkdir(parents=True, exist_ok=True)
    out = []
    for meta in staged_list:
        stored_name = f"{meta['staged_id']}{meta['ext']}"
        target = root / stored_name
        Path(meta["path"]).replace(target)
        meta_file = _staging_dir() / f"{meta['staged_id']}.json"
        if meta_file.exists():
            meta_file.unlink()
        cur = conn.execute(
            "INSERT INTO AiMessageAttachments (AiMessageId, FileName,"
            " ContentType, Size, StoragePath, ExtractedText,"
            " CreatedUtc) VALUES (?, ?, ?, ?, ?, ?, ?)",
            (message_id, meta["file_name"], meta["content_type"],
             meta["size"], stored_name,
             meta["extracted_text"] or None, ef.utc_text()))
        out.append({"id": cur.lastrowid, "file_name": meta["file_name"],
                    "content_type": meta["content_type"],
                    "size": meta["size"],
                    "is_image": meta["is_image"]})
    return out


def list_for_messages(conn, message_ids: list[int]) -> dict:
    """按消息批量取附件元数据:{message_id: [附件...]}。"""
    if not message_ids:
        return {}
    marks = ",".join("?" * len(message_ids))
    rows = conn.execute(
        f"SELECT * FROM AiMessageAttachments WHERE AiMessageId IN"
        f" ({marks}) ORDER BY Id", message_ids).fetchall()
    result: dict[int, list[dict]] = {}
    for r in rows:
        result.setdefault(r["AiMessageId"], []).append({
            "id": r["Id"], "file_name": r["FileName"],
            "content_type": r["ContentType"], "size": r["Size"],
            "is_image": (r["ContentType"] or "").startswith("image/")})
    return result


def get_file(conn, attachment_id: int):
    """取附件行 + 文件绝对路径(下载端点用);不存在返回 None。"""
    row = conn.execute(
        "SELECT * FROM AiMessageAttachments WHERE Id=?",
        (attachment_id,)).fetchone()
    if row is None:
        return None
    path = _root() / row["StoragePath"]
    if not path.exists():
        return None
    return row, path


def delete_for_conversation(conn, conversation_id: int) -> None:
    """删会话时一并删其附件记录(磁盘文件保留,与 .NET 删会话口径
    一致地不做物理清理)。"""
    conn.execute(
        "DELETE FROM AiMessageAttachments WHERE AiMessageId IN"
        " (SELECT Id FROM AiMessages WHERE AiConversationId=?)",
        (conversation_id,))
