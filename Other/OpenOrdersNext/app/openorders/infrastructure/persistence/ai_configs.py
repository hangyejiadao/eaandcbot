# -*- coding: utf-8 -*-
"""
AI 配置仓库:直连旧库 AiConfigurations 表(Kind 区分 provider/mcp)。

对外保持应用层一直用的字典形状(provider: id/name/base_url/api_key/
model/enabled;mcp: id/name/url/token/enabled),凭证按 ef.read_secret
口径读取:CfDJ8 密文先按 .NET 密钥环解密(见 dataprotection 模块),
解不出时 api_key/token 为 None 并带 secret_protected=True,调用方
据此提示重录;写回一律明文,.NET 侧同样可读。
"""

from __future__ import annotations

from . import ef, sidecar


def _provider(row) -> dict:
    secret = ef.read_secret(row["Secret"])
    return {"id": row["Id"], "name": row["Name"],
            "base_url": row["Url"], "api_key": secret,
            "model": row["Model"], "enabled": bool(row["Enabled"]),
            "secret_protected": secret is None}


def _mcp(row) -> dict:
    secret = ef.read_secret(row["Secret"])
    return {"id": row["Id"], "name": row["Name"], "url": row["Url"],
            "token": secret, "enabled": bool(row["Enabled"]),
            "secret_protected": secret is None}


def _provider_models(conn, provider_id: int) -> list[str]:
    rows = conn.execute(
        "SELECT Name FROM AiProviderModels"
        " WHERE AiConfigurationId=? ORDER BY Id",
        (provider_id,)).fetchall()
    return [r["Name"] for r in rows]


def provider_model_details(conn, provider_id: int) -> list[dict]:
    """可选模型的完整行:名称 + 多模态标记 + 边车库扩展设置(显示名/上下文窗口/思考等级)。"""
    rows = conn.execute(
        "SELECT Name, Multimodal, MultimodalCheckedUtc"
        " FROM AiProviderModels WHERE AiConfigurationId=?"
        " ORDER BY Id", (provider_id,)).fetchall()
    try:
        extras = sidecar.load_provider_model_settings(provider_id)
    except Exception:
        extras = {}
    details = []
    for r in rows:
        name = r["Name"]
        ext = extras.get(name) or {}
        details.append({
            "name": name,
            "display_name": ext.get("display_name") or name,
            "context_window": int(ext.get("context_window") or 0),
            "reasoning_efforts": list(ext.get("reasoning_efforts") or []),
            "default_reasoning_effort": ext.get("default_reasoning_effort") or "",
            "multimodal": bool(r["Multimodal"]),
            "multimodal_checked_utc": ef.utc_text(
                ef.parse_dt(r["MultimodalCheckedUtc"]))
            if r["MultimodalCheckedUtc"] else "",
        })
    return details


def get_model_multimodal(conn, provider_id: int,
                         name: str) -> dict | None:
    """查某个模型的多模态标记行;模型不在可选列表里时返回 None。"""
    for detail in provider_model_details(conn, provider_id):
        if detail["name"] == name:
            return detail
    return None


def set_model_multimodal(conn, provider_id: int, name: str,
                         multimodal: bool | None) -> None:
    """写回多模态检测/勾选结果(行不存在则补建),刷新检测时间;
    multimodal=None 表示只记录检测时间、标记不动(检测无法判定时)。"""
    row = conn.execute(
        "SELECT Id FROM AiProviderModels WHERE AiConfigurationId=?"
        " AND Name=?", (provider_id, name)).fetchone()
    stamp = ef.utc_text()
    if row is None:
        conn.execute(
            "INSERT INTO AiProviderModels (AiConfigurationId, Name,"
            " Multimodal, MultimodalCheckedUtc) VALUES (?, ?, ?, ?)",
            (provider_id, name, 1 if multimodal else 0, stamp))
    elif multimodal is None:
        conn.execute(
            "UPDATE AiProviderModels SET MultimodalCheckedUtc=?"
            " WHERE Id=?", (stamp, row["Id"]))
    else:
        conn.execute(
            "UPDATE AiProviderModels SET Multimodal=?,"
            " MultimodalCheckedUtc=? WHERE Id=?",
            (1 if multimodal else 0, stamp, row["Id"]))


def _with_models(conn, provider: dict) -> dict:
    provider["models"] = _provider_models(conn, provider["id"])
    provider["model_details"] = provider_model_details(
        conn, provider["id"])
    return provider


def set_provider_models(conn, provider_id: int,
                        names: list[str]) -> None:
    """整表替换某供应方的可选模型列表(配置时确定,对话里从中切换);
    已有多模态标记的模型保留标记与检测时间,不清零。"""
    existing = {d["name"]: d
                for d in provider_model_details(conn, provider_id)}
    conn.execute(
        "DELETE FROM AiProviderModels WHERE AiConfigurationId=?",
        (provider_id,))
    seen = set()
    for name in names:
        name = (name or "").strip()
        if not name or name in seen:
            continue
        seen.add(name)
        old = existing.get(name)
        conn.execute(
            "INSERT INTO AiProviderModels (AiConfigurationId, Name,"
            " Multimodal, MultimodalCheckedUtc) VALUES (?, ?, ?, ?)",
            (provider_id, name,
             1 if old and old["multimodal"] else 0,
             old["multimodal_checked_utc"] if old else None))


def list_providers(conn) -> list[dict]:
    rows = conn.execute(
        "SELECT * FROM AiConfigurations WHERE Kind='provider'"
        " ORDER BY Id").fetchall()
    return [_with_models(conn, _provider(r)) for r in rows]


def get_provider(conn, provider_id: int) -> dict | None:
    row = conn.execute(
        "SELECT * FROM AiConfigurations WHERE Kind='provider'"
        " AND Id=?", (provider_id,)).fetchone()
    return _with_models(conn, _provider(row)) if row else None


def first_enabled_provider(conn) -> dict | None:
    row = conn.execute(
        "SELECT * FROM AiConfigurations WHERE Kind='provider'"
        " AND Enabled=1 ORDER BY Id LIMIT 1").fetchone()
    return _with_models(conn, _provider(row)) if row else None


def create_provider(conn, name: str, base_url: str, api_key: str,
                    model: str, enabled: bool) -> int:
    cur = conn.execute(
        "INSERT INTO AiConfigurations (UserName, Kind, Type, Name,"
        " Url, Model, Secret, Content, Enabled) VALUES ('',"
        " 'provider', 'http', ?, ?, ?, ?, '', ?)",
        (name, base_url, model, api_key, 1 if enabled else 0))
    return int(cur.lastrowid)


# #47 误补种的 muse2api 默认供应方行清理(一次性):补种当时在
# 边车库 local_settings 留了标记 default_provider_seeded。标记非空
# 时,把签名与补种完全一致的行(名称/URL/默认模型/空密钥)删掉;
# 用户改过名或填过密钥的行签名对不上,不动数据。处理完清标记,
# 之后的启动直接跳过。
_SEEDED_PROVIDER_NAME = "muse2api 网关"
_SEEDED_PROVIDER_URL = "https://muse.hangyejiadao.vip/v1"
_SEEDED_PROVIDER_MODEL = "muse-spark"
_SEEDED_PROVIDER_KEY = "default_provider_seeded"


def cleanup_seeded_default_provider(conn, get_flag, set_flag) -> bool:
    """清理误补种的默认供应方行,返回是否删除了行。

    get_flag(key)->str / set_flag(key, value) 是边车库 local_settings
    的读写回调(由 web 层启动时注入 sidecar 的同名函数,本模块不
    反向依赖 sidecar)。标记为空 → 什么都不做;标记非空 → 查签名
    完全一致的 provider 行,命中且密钥仍为空才连同其
    AiProviderModels 行删除并提交;无论是否命中,最后都把标记
    置空(边车库无删除接口,空串即视为不存在)。
    """
    if not get_flag(_SEEDED_PROVIDER_KEY):
        return False
    row = conn.execute(
        "SELECT Id, Secret FROM AiConfigurations"
        " WHERE Kind='provider' AND Name=? AND Url=? AND Model=?",
        (_SEEDED_PROVIDER_NAME, _SEEDED_PROVIDER_URL,
         _SEEDED_PROVIDER_MODEL)).fetchone()
    deleted = False
    if row is not None and not row["Secret"]:
        conn.execute(
            "DELETE FROM AiProviderModels WHERE AiConfigurationId=?",
            (row["Id"],))
        delete_provider(conn, row["Id"])
        conn.commit()
        deleted = True
    set_flag(_SEEDED_PROVIDER_KEY, "")
    return deleted


def update_provider(conn, provider_id: int, name: str, base_url: str,
                    api_key: str | None, model: str,
                    enabled: bool) -> None:
    if api_key is None:  # 不改凭证(留空/*** 或原值是密文)
        conn.execute(
            "UPDATE AiConfigurations SET Name=?, Url=?, Model=?,"
            " Enabled=? WHERE Id=?",
            (name, base_url, model, 1 if enabled else 0, provider_id))
    else:
        conn.execute(
            "UPDATE AiConfigurations SET Name=?, Url=?, Model=?,"
            " Secret=?, Enabled=? WHERE Id=?",
            (name, base_url, model, api_key,
             1 if enabled else 0, provider_id))


def delete_provider(conn, provider_id: int) -> None:
    conn.execute(
        "DELETE FROM AiConfigurations WHERE Kind='provider' AND Id=?",
        (provider_id,))


def list_mcp_configs(conn) -> list[dict]:
    rows = conn.execute(
        "SELECT * FROM AiConfigurations WHERE Kind='mcp'"
        " ORDER BY Id").fetchall()
    return [_mcp(r) for r in rows]


def get_mcp_config(conn, config_id: int) -> dict | None:
    row = conn.execute(
        "SELECT * FROM AiConfigurations WHERE Kind='mcp' AND Id=?",
        (config_id,)).fetchone()
    return _mcp(row) if row else None


def first_enabled_mcp(conn) -> dict | None:
    row = conn.execute(
        "SELECT * FROM AiConfigurations WHERE Kind='mcp'"
        " AND Enabled=1 ORDER BY Id LIMIT 1").fetchone()
    return _mcp(row) if row else None


def create_mcp_config(conn, name: str, url: str, token: str,
                      enabled: bool) -> int:
    cur = conn.execute(
        "INSERT INTO AiConfigurations (UserName, Kind, Type, Name,"
        " Url, Model, Secret, Content, Enabled) VALUES ('',"
        " 'mcp', 'http', ?, ?, '', ?, '', ?)",
        (name, url, token, 1 if enabled else 0))
    return int(cur.lastrowid)


def update_mcp_config(conn, config_id: int, name: str, url: str,
                      token: str | None, enabled: bool) -> None:
    if token is None:
        conn.execute(
            "UPDATE AiConfigurations SET Name=?, Url=?, Enabled=?"
            " WHERE Id=?",
            (name, url, 1 if enabled else 0, config_id))
    else:
        conn.execute(
            "UPDATE AiConfigurations SET Name=?, Url=?, Secret=?,"
            " Enabled=? WHERE Id=?",
            (name, url, token, 1 if enabled else 0, config_id))


def delete_mcp_config(conn, config_id: int) -> None:
    conn.execute(
        "DELETE FROM AiConfigurations WHERE Kind='mcp' AND Id=?",
        (config_id,))


def _skill(row) -> dict:
    return {"id": row["Id"], "name": row["Name"],
            "content": row["Content"] or "",
            "enabled": bool(row["Enabled"])}


def list_skills(conn) -> list[dict]:
    rows = conn.execute(
        "SELECT * FROM AiConfigurations WHERE Kind='skill'"
        " ORDER BY Id").fetchall()
    return [_skill(r) for r in rows]


def get_skill(conn, skill_id: int) -> dict | None:
    row = conn.execute(
        "SELECT * FROM AiConfigurations WHERE Kind='skill' AND Id=?",
        (skill_id,)).fetchone()
    return _skill(row) if row else None


def create_skill(conn, name: str, content: str, enabled: bool) -> int:
    cur = conn.execute(
        "INSERT INTO AiConfigurations (UserName, Kind, Type, Name,"
        " Url, Model, Secret, Content, Enabled) VALUES ('',"
        " 'skill', 'http', ?, '', '', '', ?, ?)",
        (name, content, 1 if enabled else 0))
    return int(cur.lastrowid)


def update_skill(conn, skill_id: int, name: str, content: str,
                 enabled: bool) -> None:
    conn.execute(
        "UPDATE AiConfigurations SET Name=?, Content=?, Enabled=?"
        " WHERE Kind='skill' AND Id=?",
        (name, content, 1 if enabled else 0, skill_id))


def delete_skill(conn, skill_id: int) -> None:
    conn.execute(
        "DELETE FROM AiConfigurations WHERE Kind='skill' AND Id=?",
        (skill_id,))
