"""Markdown 运行报告生成器（供端到端管线在 run 目录写 report.md）。"""

from __future__ import annotations

from pathlib import Path


def write_report(run_dir: str | Path, sections: list[tuple[str, str]]) -> str:
    """按「标题 + 内容块」顺序拼装 Markdown 报告并写入 run 目录。

    参数：
        run_dir: 运行产物目录。
        sections: [(章节标题, Markdown 内容)] 列表，按传入顺序输出。

    返回：
        str: 报告文件绝对路径。
    """
    lines = ["# Breakout ML pipeline report", ""]
    for title, content in sections:
        lines.append(f"## {title}")
        lines.append("")
        lines.append(str(content))
        lines.append("")
    path = Path(run_dir) / "report.md"
    path.write_text("\n".join(lines), encoding="utf-8")
    return str(path)
