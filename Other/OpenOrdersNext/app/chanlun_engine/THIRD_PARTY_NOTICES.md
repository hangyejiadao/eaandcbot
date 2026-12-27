# Third-party notices / 第三方许可说明

Project-owned code is covered by [Apache-2.0](LICENSE), including the owner's
research engine and chart integration released in this public edition.
Third-party distributions retain their own licenses and notices.

本公开版的自有引擎、图表集成及应用代码采用 Apache-2.0；第三方发行包保留原许可。

| Component / 组件 | Version / 版本 | License and source / 许可与源码 |
| --- | --- | --- |
| Pyodide | 314.0.7 | MPL-2.0; [local license](vendor/pyodide/LICENSE), [upstream source](https://github.com/pyodide/pyodide/tree/314.0.7) |
| Bundled CPython / 内置 CPython | 3.14 | [PSF license](vendor/pyodide/CPYTHON_LICENSE), [source](https://github.com/python/cpython/tree/3.14) |
| TradingView Lightweight Charts | 5.2.1 | Apache-2.0; [LICENSE](vendor/research-charts/vendor/LICENSE), [NOTICE](vendor/research-charts/vendor/NOTICE), [source](https://github.com/tradingview/lightweight-charts/tree/v5.2.1) |
| Fancy Canvas | See bundled package / 见包内版本 | [LICENSE](vendor/research-charts/vendor/fancy-canvas/LICENSE), [package](vendor/research-charts/vendor/fancy-canvas/package.json) |

The vendored runtime distributions are unmodified. Their upstream notices,
including bundled dependencies, are retained. Pyodide's package metadata and
lockfile describe the runtime; the application loads no optional Python packages.
TradingView attribution and a link are available on the [About page](docs/engine.html).
The application disables the in-chart logo through the supported `attributionLogo`
option. The project-owned wrapper is an
independent integration and contains no TradingView commercial Advanced Charts
distribution. No ECharts bundle is required by this public edition.

The project-owned wrapper updates indicator legends separately from drawing
geometry. Local wrapper changes are fingerprinted in `vendor/manifest.json`;
`source-manifest.json` retains the original archive's provenance and hashes.

内置运行时发行文件保持原样，附带依赖的声明和许可一并保留。应用不加载额外
Python 包。[关于页面](docs/engine.html)保留 TradingView 署名和链接，图内标识通过官方
`attributionLogo` 选项关闭。自有封装不含其商业 Advanced Charts
发行代码。本公开版不依赖 ECharts。

Source URLs are attribution links; application computation uses same-origin local
assets. The software license does not grant access to, or redistribution rights
for, any market data. Original lessons and book figures are not bundled.

上述网址用于来源署名；应用计算读取本地同源资源。软件许可不包含行情访问或
再分发权，仓库未附带原著和书籍原图。

## QR Code Generator

qrcode-generator 2.0.4 by Kazuhiko Arase, MIT License. Distribution and license are retained under `vendor/ui/qrcode/`; the frozen source manifest records the official source, npm integrity and file hashes. QR generation runs locally without network access.

## Optional authentication service

- Better Auth 1.7.20: MIT; https://github.com/better-auth/better-auth
- Casdoor 4.27.1 (4.23.0 for previously prepared instances): Apache-2.0; downloaded separately from the official release, not
  included in the static asset bundle: https://github.com/casdoor/casdoor
- openid-client 6.8.8: MIT; https://github.com/panva/openid-client
- Express 5.3.0 and express-session 1.19.0: MIT; https://github.com/expressjs

可选认证依赖由锁文件固定；Casdoor 运行文件、密钥和数据库均不进入静态资源包。

## Guided onboarding

Driver.js 1.14.0 by Kamran Ahmed, MIT License; https://driverjs.com/.
The original ESM distribution, stylesheet and license are retained under
`vendor/ui/driver/`. Its source manifest records the npm archive integrity and
file hashes. It loads from this site only when the user starts the optional tour.
