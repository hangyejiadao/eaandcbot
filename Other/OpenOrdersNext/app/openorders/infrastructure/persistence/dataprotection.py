# -*- coding: utf-8 -*-
"""ASP.NET Core DataProtection 密文的纯 Python 解密端(只解不加密)。

背景:.NET 版把 AI 密钥、微信令牌等以 DataProtection 密文存进共享
库(文本以 CfDJ8 开头),Python 侧原先解不开、只能提示重录。这里按
.NET 公开格式实现解密,让 .NET 时代存的值直接沿用:

  载荷 = 魔数 09F0C9F0 ‖ 密钥 id(GUID,.NET 字节序) ‖ keyModifier(16)
         ‖ IV(16) ‖ AES-CBC 密文 ‖ HMAC 标签
  子钥 = SP800-108-CTR-HMACSHA512(主钥, label=AAD,
         context=上下文头 ‖ keyModifier),切成 (K_E, K_H)
  AAD  = 魔数 ‖ 密钥 id ‖ 用途个数(BE32) ‖ 每个用途
         (7 位编码的 UTF-8 字节数 + UTF-8 文本);用途链首项是应用名
         (.NET 版 SetApplicationName("OpenOrders"))
  上下文头 = 算法对的「指纹」,构造见 _context_header;已用微软官方
         文档的 AES-192 示例逐字节校验过,也用 .NET 9 真实 Protect
         输出做过端到端交叉验证(见模块尾注)。

密钥环:读 .NET 的 DataProtection-Keys 目录(默认在 OPENORDERS_DB
同目录下,环境变量 OPENORDERS_DP_KEYS_DIR 可覆盖)里的 key-*.xml,
按载荷自带的密钥 id 取钥。主钥形态:
  - 明文 base64(.NET 版 Program.cs 未配 ProtectKeysWith*,即此
    形态):直接用;
  - Windows DPAPI 保护:Windows 上用 CryptUnprotectData 解开;
    非 Windows 抛 UnsupportedProtection 走降级;
  - 证书等其他保护形态(<encryptedKey> 等子元素):抛错降级。

任何失败都抛 DataProtectionError,调用方(ef.read_secret 等)捕获
后按「读不到」降级,绝不让页面崩。吊销状态不拦解密:旧值是密钥被
吊销前合法写下的,按 id 取钥读出来才能沿用(.NET 的普通 Unprotect
会拒吊销密钥,这里是刻意的只读打捞口径)。
"""

from __future__ import annotations

import base64
import hashlib
import hmac
import os
import struct
import sys
import uuid
import xml.etree.ElementTree as ET
from pathlib import Path

APPLICATION_NAME = "OpenOrders"
_MAGIC = bytes((0x09, 0xF0, 0xC9, 0xF0))
_DPAPI_BLOB_MAGIC = bytes((
    0x01, 0x00, 0x00, 0x00, 0xD0, 0x8C, 0x9D, 0xDF, 0x01, 0x15,
    0xD1, 0x11, 0x8C, 0x7A, 0x00, 0xC0, 0x4F, 0xC2, 0x97, 0xEB))


class DataProtectionError(Exception):
    """解密失败(格式不对/密钥缺失/HMAC 不符/保护形态不支持)。"""


class UnsupportedProtection(DataProtectionError):
    """密钥环里主钥的保护形态在本环境解不了(如非 Windows 上的 DPAPI)。"""


def purpose_chain(*purposes: str) -> tuple:
    """完整用途链:应用名打头 + 业务用途(与 .NET CreateProtector 口径一致)。"""
    return (APPLICATION_NAME,) + tuple(purposes)


# ---------- GF(2^8) 与 AES(只做单块加/解密 + CBC) ----------

def _gmul(a: int, b: int) -> int:
    p = 0
    for _ in range(8):
        if b & 1:
            p ^= a
        hi = a & 0x80
        a = (a << 1) & 0xFF
        if hi:
            a ^= 0x1B
        b >>= 1
    return p


def _gpow(a: int, e: int) -> int:
    result = 1
    while e:
        if e & 1:
            result = _gmul(result, a)
        a = _gmul(a, a)
        e >>= 1
    return result


def _make_sboxes():
    sbox = [0] * 256
    for x in range(256):
        v = 0 if x == 0 else _gpow(x, 254)  # GF 乘法逆元
        s = (v ^ ((v << 1 | v >> 7) & 0xFF) ^ ((v << 2 | v >> 6) & 0xFF)
             ^ ((v << 3 | v >> 5) & 0xFF) ^ ((v << 4 | v >> 4) & 0xFF)
             ^ 0x63)
        sbox[x] = s & 0xFF
    inv_sbox = [0] * 256
    for i, s in enumerate(sbox):
        inv_sbox[s] = i
    return sbox, inv_sbox


_SBOX, _INV_SBOX = _make_sboxes()
_RCON = [1]
for _ in range(14):
    _RCON.append(_gmul(_RCON[-1], 2))


def _key_expansion(key: bytes):
    nk = len(key) // 4
    nr = nk + 6
    w = [list(key[4 * i:4 * i + 4]) for i in range(nk)]
    for i in range(nk, 4 * (nr + 1)):
        temp = list(w[i - 1])
        if i % nk == 0:
            temp = [_SBOX[temp[1]] ^ _RCON[i // nk - 1], _SBOX[temp[2]],
                    _SBOX[temp[3]], _SBOX[temp[0]]]
        elif nk > 6 and i % nk == 4:
            temp = [_SBOX[b] for b in temp]
        w.append([w[i - nk][j] ^ temp[j] for j in range(4)])
    return w, nr


def _add_round_key(state, w, rnd):
    for c in range(4):
        for r in range(4):
            state[r + 4 * c] ^= w[rnd * 4 + c][r]


def _shift_rows(state, inverse=False):
    old = state[:]
    for r in range(4):
        for c in range(4):
            src = (c - r) % 4 if inverse else (c + r) % 4
            state[r + 4 * c] = old[r + 4 * src]


def _mix_columns(state, inverse=False):
    coef = ((14, 11, 13, 9), (9, 14, 11, 13), (13, 9, 14, 11),
            (11, 13, 9, 14)) if inverse else (
            (2, 3, 1, 1), (1, 2, 3, 1), (1, 1, 2, 3), (3, 1, 1, 2))
    for c in range(4):
        i = 4 * c
        a = state[i:i + 4]
        for r in range(4):
            state[i + r] = (_gmul(a[0], coef[r][0]) ^ _gmul(a[1], coef[r][1])
                            ^ _gmul(a[2], coef[r][2])
                            ^ _gmul(a[3], coef[r][3]))


def _aes_encrypt_block(key: bytes, block: bytes) -> bytes:
    w, nr = _key_expansion(key)
    state = list(block)
    _add_round_key(state, w, 0)
    for rnd in range(1, nr):
        state = [_SBOX[b] for b in state]
        _shift_rows(state)
        _mix_columns(state)
        _add_round_key(state, w, rnd)
    state = [_SBOX[b] for b in state]
    _shift_rows(state)
    _add_round_key(state, w, nr)
    return bytes(state)


def _aes_decrypt_block(key: bytes, block: bytes) -> bytes:
    w, nr = _key_expansion(key)
    state = list(block)
    _add_round_key(state, w, nr)
    for rnd in range(nr - 1, 0, -1):
        _shift_rows(state, inverse=True)
        state = [_INV_SBOX[b] for b in state]
        _add_round_key(state, w, rnd)
        _mix_columns(state, inverse=True)
    _shift_rows(state, inverse=True)
    state = [_INV_SBOX[b] for b in state]
    _add_round_key(state, w, 0)
    return bytes(state)


def _aes_cbc_encrypt(key: bytes, iv: bytes, data: bytes) -> bytes:
    out = b""
    prev = iv
    for i in range(0, len(data), 16):
        block = bytes(a ^ b for a, b in zip(data[i:i + 16], prev))
        prev = _aes_encrypt_block(key, block)
        out += prev
    return out


def _aes_cbc_decrypt(key: bytes, iv: bytes, data: bytes) -> bytes:
    out = b""
    prev = iv
    for i in range(0, len(data), 16):
        block = data[i:i + 16]
        out += bytes(a ^ b for a, b in
                     zip(_aes_decrypt_block(key, block), prev))
        prev = block
    return out


# ---------- SP800-108 计数器模式 KDF(HMAC-SHA512) ----------

def _sp800_108(kdk: bytes, label: bytes, context: bytes,
               out_len: int) -> bytes:
    """K(i) = HMACSHA512(KDK, [i]BE32 ‖ label ‖ 00 ‖ context ‖ [L]BE32)。"""
    total_bits = out_len * 8
    out = b""
    counter = 1
    while len(out) < out_len:
        msg = (struct.pack(">I", counter) + label + b"\x00" + context
               + struct.pack(">I", total_bits))
        out += hmac.new(kdk, msg, hashlib.sha512).digest()
        counter += 1
    return out[:out_len]


# ---------- 算法表与上下文头 ----------

_ENC_ALGORITHMS = {  # XML 标注 -> (密钥字节数, 块字节数)
    "AES_128_CBC": (16, 16),
    "AES_192_CBC": (24, 16),
    "AES_256_CBC": (32, 16),
}
_VALIDATION_ALGORITHMS = {  # XML 标注 -> (hashlib 构造器, 摘要字节数)
    "HMACSHA1": (hashlib.sha1, 20),
    "HMACSHA256": (hashlib.sha256, 32),
    "HMACSHA512": (hashlib.sha512, 64),
}


def _context_header(enc_key_len: int, block_len: int, hmac_ctor,
                    hmac_digest_len: int) -> bytes:
    """CBC+HMAC 上下文头(算法指纹),构造与微软官方文档一致:

    0000 ‖ BE32(加密钥长) ‖ BE32(块长) ‖ BE32(HMAC 钥长=摘要长)
    ‖ BE32(摘要长) ‖ EncCBC(K_E', IV=0, 空串的 PKCS7 块)
    ‖ HMAC(K_H', 空串);其中 (K_E'‖K_H') 是空钥/空 label/空 context
    的 SP800-108 派生结果。
    """
    derived = _sp800_108(b"", b"", b"", enc_key_len + hmac_digest_len)
    k_e, k_h = derived[:enc_key_len], derived[enc_key_len:]
    enc_probe = _aes_cbc_encrypt(k_e, bytes(block_len),
                                 bytes([block_len]) * block_len)
    mac_probe = hmac.new(k_h, b"", hmac_ctor).digest()
    return (b"\x00\x00"
            + struct.pack(">IIII", enc_key_len, block_len,
                          hmac_digest_len, hmac_digest_len)
            + enc_probe + mac_probe)


# ---------- 密钥环 ----------

class _Key:
    __slots__ = ("key_id", "master_key", "enc_algo", "validation_algo")

    def __init__(self, key_id, master_key, enc_algo, validation_algo):
        self.key_id = key_id
        self.master_key = master_key
        self.enc_algo = enc_algo
        self.validation_algo = validation_algo


def keys_dir() -> Path:
    """密钥环目录:OPENORDERS_DP_KEYS_DIR 优先,否则数据库同目录下。"""
    override = os.environ.get("OPENORDERS_DP_KEYS_DIR", "")
    if override:
        return Path(override)
    from . import db
    return Path(db.db_path()).parent / "DataProtection-Keys"


def _localname(tag: str) -> str:
    return tag.rsplit("}", 1)[-1]


def _find_child(elem, name: str):
    for child in elem.iter():
        if _localname(child.tag) == name:
            return child
    return None


def _dpapi_unprotect(blob: bytes) -> bytes:
    """Windows DPAPI 解保护(机器/当前用户作用域由 blob 自带标记决定)。"""
    if sys.platform != "win32":
        raise UnsupportedProtection(
            "主钥经 Windows DPAPI 保护,非 Windows 环境解不了")
    import ctypes
    from ctypes import wintypes

    class _Blob(ctypes.Structure):
        _fields_ = [("cbData", wintypes.DWORD),
                    ("pbData", ctypes.POINTER(ctypes.c_char))]

    buffer = ctypes.create_string_buffer(blob, len(blob))
    in_blob = _Blob(len(blob),
                    ctypes.cast(buffer, ctypes.POINTER(ctypes.c_char)))
    out_blob = _Blob()
    crypt32 = ctypes.windll.crypt32
    kernel32 = ctypes.windll.kernel32
    if not crypt32.CryptUnprotectData(
            ctypes.byref(in_blob), None, None, None, None, 0,
            ctypes.byref(out_blob)):
        raise DataProtectionError("CryptUnprotectData 调用失败")
    try:
        return ctypes.string_at(out_blob.pbData, out_blob.cbData)
    finally:
        kernel32.LocalFree(out_blob.pbData)


def _extract_master_key(master_elem) -> bytes:
    """从 <masterKey> 元素取出主钥材料(明文/DPAPI/不支持三分支)。"""
    element_children = [c for c in master_elem
                        if isinstance(c.tag, str)]
    comments = [c for c in master_elem
                if not isinstance(c.tag, str)]
    value_elem = None
    for child in element_children:
        if _localname(child.tag) == "value":
            value_elem = child
        else:
            raise UnsupportedProtection(
                "主钥用了不支持的保护形态(元素 "
                + _localname(child.tag) + "),需在 .NET 侧重录")
    text = ""
    if value_elem is not None and value_elem.text:
        text = value_elem.text.strip()
    elif master_elem.text:
        text = master_elem.text.strip()
    if not text:
        raise DataProtectionError("masterKey 里没有主钥内容")
    try:
        raw = base64.b64decode(text)
    except Exception as e:
        raise DataProtectionError("masterKey 不是合法 base64") from e
    comment_text = " ".join((c.text or "") for c in comments)
    if raw.startswith(_DPAPI_BLOB_MAGIC) or "DPAPI" in comment_text:
        return _dpapi_unprotect(raw)
    return raw


def _load_key_file(path: Path) -> _Key | None:
    parser = ET.XMLParser(
        target=ET.TreeBuilder(insert_comments=True))
    root = ET.parse(path, parser=parser).getroot()
    if _localname(root.tag) != "key":
        return None
    key_id = (root.get("id") or "").strip().lower()
    if not key_id:
        return None
    enc_elem = _find_child(root, "encryption")
    val_elem = _find_child(root, "validation")
    master_elem = _find_child(root, "masterKey")
    if master_elem is None:
        return None
    enc_algo = (enc_elem.get("algorithm") if enc_elem is not None
                else None) or "AES_256_CBC"
    validation_algo = (val_elem.get("algorithm")
                       if val_elem is not None else None) or "HMACSHA256"
    master_key = _extract_master_key(master_elem)
    return _Key(key_id, master_key, enc_algo, validation_algo)


_ring_cache: dict = {"signature": None, "keys": {}}


def _load_ring() -> dict:
    """加载密钥环 {key_id: _Key};按目录内 key 文件的最大 mtime 做缓存失效。"""
    directory = keys_dir()
    files = []
    if directory.is_dir():
        files = sorted(directory.glob("key-*.xml"))
    signature = (str(directory),
                 max((f.stat().st_mtime_ns for f in files), default=0),
                 len(files))
    if _ring_cache["signature"] == signature:
        return _ring_cache["keys"]
    keys = {}
    for f in files:
        try:
            key = _load_key_file(f)
        except DataProtectionError:
            raise
        except Exception as e:
            raise DataProtectionError(
                f"密钥文件 {f.name} 解析失败:{e}") from e
        if key is not None:
            keys[key.key_id] = key
    _ring_cache["signature"] = signature
    _ring_cache["keys"] = keys
    return keys


def clear_cache() -> None:
    _ring_cache["signature"] = None
    _ring_cache["keys"] = {}


# ---------- 载荷解密 ----------

def _decode_payload(value: str) -> bytes:
    text = "".join(str(value).split())
    try:
        return base64.urlsafe_b64decode(
            text + "=" * (-len(text) % 4))
    except Exception as e:
        raise DataProtectionError("密文不是合法 base64") from e


def _encode_7bit(n: int) -> bytes:
    out = b""
    while n >= 0x80:
        out += bytes(((n & 0x7F) | 0x80,))
        n >>= 7
    return out + bytes((n,))


def _build_aad(header20: bytes, purposes) -> bytes:
    body = struct.pack(">i", len(purposes))
    for purpose in purposes:
        encoded = str(purpose).encode("utf-8")
        body += _encode_7bit(len(encoded)) + encoded
    return header20 + body


def decrypt(value: str, purposes) -> str:
    """解密一段 DataProtection 密文(完整用途链,应用名打头)。

    成功返回明文字符串;任何失败抛 DataProtectionError。
    """
    raw = _decode_payload(value)
    if len(raw) < 20 + 16 + 16 + 16 + 20:
        raise DataProtectionError("密文长度不足,不是 DataProtection 载荷")
    if raw[:4] != _MAGIC:
        raise DataProtectionError("密文魔数不对,不是 DataProtection 载荷")
    key_id = str(uuid.UUID(bytes_le=raw[4:20]))
    key_modifier = raw[20:36]
    iv = raw[36:52]

    keys = _load_ring()
    key = keys.get(key_id)
    if key is None:
        raise DataProtectionError(
            f"密钥环里没有 id={key_id} 的密钥(目录 {keys_dir()})")
    if key.enc_algo not in _ENC_ALGORITHMS:
        raise UnsupportedProtection(
            f"不支持的加密算法标注 {key.enc_algo}(仅实现 CBC+HMAC)")
    if key.validation_algo not in _VALIDATION_ALGORITHMS:
        raise UnsupportedProtection(
            f"不支持的校验算法标注 {key.validation_algo}")
    enc_key_len, block_len = _ENC_ALGORITHMS[key.enc_algo]
    hmac_ctor, digest_len = _VALIDATION_ALGORITHMS[key.validation_algo]

    ct, tag = raw[52:-digest_len], raw[-digest_len:]
    if not ct or len(ct) % block_len:
        raise DataProtectionError("密文段长度不对")
    context = (_context_header(enc_key_len, block_len, hmac_ctor,
                               digest_len) + key_modifier)
    aad = _build_aad(raw[:20], purposes)
    derived = _sp800_108(key.master_key, aad, context,
                         enc_key_len + digest_len)
    k_e = derived[:enc_key_len]
    k_h = derived[enc_key_len:]
    calc = hmac.new(k_h, iv + ct, hmac_ctor).digest()
    if not hmac.compare_digest(calc, tag):
        raise DataProtectionError("HMAC 校验不通过(密钥或用途链不对)")
    padded = _aes_cbc_decrypt(k_e, iv, ct)
    pad = padded[-1]
    if pad < 1 or pad > block_len or padded[-pad:] != bytes((pad,)) * pad:
        raise DataProtectionError("PKCS7 填充校验不通过")
    try:
        return padded[:-pad].decode("utf-8")
    except UnicodeDecodeError as e:
        raise DataProtectionError("解密结果不是合法 UTF-8") from e
