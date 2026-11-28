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

from . import ef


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


def _with_models(conn, provider: dict) -> dict:
    provider["models"] = _provider_models(conn, provider["id"])
    return provider


def set_provider_models(conn, provider_id: int,
                        names: list[str]) -> None:
    """整表替换某供应方的可选模型列表(配置时确定,对话里从中切换)。"""
    conn.execute(
        "DELETE FROM AiProviderModels WHERE AiConfigurationId=?",
        (provider_id,))
    seen = set()
    for name in names:
        name = (name or "").strip()
        if not name or name in seen:
            continue
        seen.add(name)
        conn.execute(
            "INSERT INTO AiProviderModels (AiConfigurationId, Name,"
            " Multimodal, MultimodalCheckedUtc) VALUES (?, ?, 0, NULL)",
            (provider_id, name))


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
