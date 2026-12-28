# -*- coding: utf-8 -*-
"""TradeX 布局数据库权威同步与默认激活布局回归测试。"""

from __future__ import annotations

import json
import os
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

APP_ROOT = Path(__file__).resolve().parents[1]
if str(APP_ROOT) not in sys.path:
    sys.path.insert(0, str(APP_ROOT))

from fastapi.testclient import TestClient

from openorders.infrastructure.persistence import db as main_db
from openorders.infrastructure.persistence import sidecar
from openorders.web import app as web_app


class _TempDbMixin:
    def _enter_temp_db(self):
        self._tmp = tempfile.TemporaryDirectory()
        self._db_file = str(Path(self._tmp.name) / "test-openorders.db")
        self._orig_env = {
            "OPENORDERS_DB": os.environ.get("OPENORDERS_DB"),
            "OPENORDERS_SIDECAR_DB": os.environ.get("OPENORDERS_SIDECAR_DB"),
        }
        os.environ["OPENORDERS_DB"] = self._db_file
        os.environ.pop("OPENORDERS_SIDECAR_DB", None)
        main_db._initialized_path = None
        sidecar._ready_path = None
        main_db.init()

    def _exit_temp_db(self):
        for k, v in self._orig_env.items():
            if v is None:
                os.environ.pop(k, None)
            else:
                os.environ[k] = v
        main_db._initialized_path = None
        sidecar._ready_path = None
        self._tmp.cleanup()


class TradeXActiveLayoutStoreTests(_TempDbMixin, unittest.TestCase):
    def setUp(self):
        self._enter_temp_db()

    def tearDown(self):
        self._exit_temp_db()

    def test_prefers_default_over_newer_my_layout_when_unset(self):
        self.assertIsNone(sidecar.resolve_active_tradex_layout("admin"))

        code, r_def = sidecar.handle_tradex_layouts_post(
            "/api/layouts/save",
            json.dumps({
                "kind": "layouts",
                "id": "lay_default",
                "name": "default",
                "summary": "XAUUSD 1H · 5 indicators",
                "doc": {
                    "v": 1,
                    "hub": {"key": "XAUUSD", "broker": "mt5",
                            "ticker": "XAUUSD", "tf": "H1", "engine": "vela"},
                    "theme": {"preset": "graphite"},
                    "inds": [{"key": "n:rsi:1", "name": "RSI", "on": True}],
                },
            }).encode("utf-8"),
        )
        self.assertEqual(code, 200)
        self.assertEqual(r_def["id"], "lay_default")

        # 模拟另一端稍后自动保存了空图 My layout（saved_at 更晚）
        code, _ = sidecar.handle_tradex_layouts_post(
            "/api/layouts/save",
            json.dumps({
                "kind": "layouts",
                "id": "lay_my",
                "name": "My layout",
                "summary": "XAUUSD 1H · 0 indicators",
                "doc": {"v": 1, "hub": {"key": "XAUUSD"}, "inds": []},
            }).encode("utf-8"),
        )
        self.assertEqual(code, 200)
        conn = sidecar.connect()
        try:
            conn.execute(
                "UPDATE tradex_chart_layouts SET saved_at=1000 WHERE id='lay_default'"
            )
            conn.execute(
                "UPDATE tradex_chart_layouts SET saved_at=2000 WHERE id='lay_my'"
            )
            conn.commit()
        finally:
            conn.close()

        # 未显式设置激活布局时，优先返回名为 default 的布局而非更新的 My layout
        resolved = sidecar.resolve_active_tradex_layout("admin")
        self.assertIsNotNone(resolved)
        self.assertEqual(resolved["id"], "lay_default")
        self.assertEqual(resolved["name"], "default")
        self.assertEqual(len(resolved["doc"]["inds"]), 1)

    def test_explicit_active_layout_and_delete_cleanup(self):
        for lid, name in (("lay_a", "default"), ("lay_b", "Scalp")):
            sidecar.handle_tradex_layouts_post(
                "/api/layouts/save",
                json.dumps({
                    "kind": "layouts",
                    "id": lid,
                    "name": name,
                    "doc": {"v": 1, "inds": []},
                }).encode("utf-8"),
            )

        self.assertFalse(sidecar.set_active_tradex_layout_id("admin", "missing"))
        self.assertTrue(sidecar.set_active_tradex_layout_id("admin", "lay_b"))
        self.assertEqual(sidecar.get_active_tradex_layout_id("admin"), "lay_b")
        resolved = sidecar.resolve_active_tradex_layout("admin")
        self.assertEqual(resolved["id"], "lay_b")

        # 删除当前激活布局后应清理悬空指针，回退到 default
        code, _ = sidecar.handle_tradex_layouts_post(
            "/api/layouts/delete",
            json.dumps({"kind": "layouts", "id": "lay_b"}).encode("utf-8"),
        )
        self.assertEqual(code, 200)
        self.assertEqual(sidecar.get_active_tradex_layout_id("admin"), "")
        resolved2 = sidecar.resolve_active_tradex_layout("admin")
        self.assertEqual(resolved2["id"], "lay_a")


class TradeXActiveLayoutApiAndPatchTests(_TempDbMixin, unittest.TestCase):
    def setUp(self):
        self._enter_temp_db()

    def tearDown(self):
        self._exit_temp_db()

    def test_active_layout_endpoints_and_save_updates_active(self):
        client = TestClient(web_app.app)
        with (
            mock.patch.object(web_app, "_tradex_check", return_value="admin"),
            mock.patch.object(web_app._users, "validate_token", return_value="admin"),
            mock.patch.object(web_app._users, "admin_must_change_password", return_value=False),
            mock.patch.object(web_app, "_license_gate_blocks", return_value=False),
            mock.patch.object(web_app._tradex, "_server", object()),
        ):
            r0 = client.get("/api/tradex/active-layout")
            self.assertEqual(r0.status_code, 200)
            self.assertEqual(r0.json()["id"], "")

            # 通过 /tradex/api/layouts/save 保存布局会自动设为当前激活布局
            r1 = client.post(
                "/tradex/api/layouts/save",
                json={
                    "kind": "layouts",
                    "id": "def01",
                    "name": "default",
                    "summary": "XAUUSD 1H · 2 indicators",
                    "doc": {
                        "v": 1,
                        "hub": {"key": "XAUUSD", "tf": "H1", "engine": "vela"},
                        "theme": {"preset": "tradex"},
                        "inds": [{"key": "rsi:1", "on": True}],
                    },
                },
            )
            self.assertEqual(r1.status_code, 200)

            # 保存指标模板不应覆盖当前激活布局
            r_tpl = client.post(
                "/tradex/api/layouts/save",
                json={
                    "kind": "templates",
                    "id": "tpl01",
                    "name": "MyTpl",
                    "doc": {"v": 1, "inds": []},
                },
            )
            self.assertEqual(r_tpl.status_code, 200)

            r_get = client.get("/api/tradex/active-layout")
            self.assertEqual(r_get.status_code, 200)
            body = r_get.json()
            self.assertEqual(body["id"], "def01")
            self.assertEqual(body["name"], "default")
            self.assertEqual(body["doc"]["hub"]["tf"], "H1")
            self.assertIn("no-store", r_get.headers.get("cache-control", ""))

            # 另存第二个布局并切回 def01
            client.post(
                "/tradex/api/layouts/save",
                json={"kind": "layouts", "id": "other02", "name": "Other",
                      "doc": {"v": 1, "inds": []}},
            )
            self.assertEqual(
                client.get("/api/tradex/active-layout").json()["id"], "other02"
            )
            r_put = client.put("/api/tradex/active-layout", json={"id": "def01"})
            self.assertEqual(r_put.status_code, 200)
            self.assertEqual(
                client.get("/api/tradex/active-layout").json()["id"], "def01"
            )

            # 不存在的 ID 返回 404
            r_bad = client.put(
                "/api/tradex/active-layout", json={"id": "nonexistent"}
            )
            self.assertEqual(r_bad.status_code, 404)

    def test_rewrite_patches_hub_html_and_layouts_js(self):
        hub_src = (
            '<!doctype html><html><head><meta charset="utf-8">\n'
            '<script src="theme.js"></script>\n'
            '</head><body>\n'
            '<script src="pine_convert.js"></script>\n'
            '<script src="layouts.js"></script>\n'
            '</body></html>'
        )
        hub_out = web_app._tradex_rewrite(
            hub_src.encode("utf-8"), "hub.html"
        ).decode("utf-8")
        idx_sync = hub_out.find('id="oo-layout-sync"')
        idx_theme = hub_out.find('<script src="theme.js"></script>')
        self.assertGreater(idx_sync, -1)
        self.assertGreater(idx_theme, idx_sync)
        self.assertIn('"/api/tradex/active-layout"', hub_out)
        self.assertNotIn('"/tradex/api/tradex/active-layout"', hub_out)

        layouts_src = (
            'const r = await fetch("/api/layouts" + path);\n'
            'async function loadLayout(id) {\n'
            '      lsSet(LS_ID, id); location.reload();\n'
            '}\n'
        )
        layouts_out = web_app._tradex_rewrite(
            layouts_src.encode("utf-8"), "layouts.js"
        ).decode("utf-8")
        self.assertIn('"/tradex/api/layouts"', layouts_out)
        self.assertIn('fetch("/api/tradex/active-layout"', layouts_out)
        self.assertNotIn('"/tradex/api/tradex/active-layout"', layouts_out)

        # 如本机存在上游 TradeX 源码，额外校验真实文件锚点命中
        upstream_hub = Path(r"E:\open-source-tradingview\hub\hub.html")
        upstream_layouts = Path(r"E:\open-source-tradingview\hub\layouts.js")
        if upstream_hub.is_file():
            out = web_app._tradex_rewrite(
                upstream_hub.read_bytes(), "hub.html"
            ).decode("utf-8")
            self.assertIn('id="oo-layout-sync"', out)
            self.assertLess(
                out.find('id="oo-layout-sync"'),
                out.find('<script src="theme.js"></script>'),
            )
        if upstream_layouts.is_file():
            out = web_app._tradex_rewrite(
                upstream_layouts.read_bytes(), "layouts.js"
            ).decode("utf-8")
            self.assertIn('fetch("/api/tradex/active-layout"', out)


if __name__ == "__main__":
    unittest.main()
