# SuperEa MT5 自动部署

工作流 [deploy-superea-mt5.yml](../.github/workflows/deploy-superea-mt5.yml) 会在 `main` 或 `develop` 分支更新 `SuperEa/SuperEa.ex5` 时，将编译好的 EA 部署到 Windows MT5 主机，然后重启指定的终端。也可以在 GitHub Actions 页面手动运行。

工作流部署的是现有 `.ex5` 文件，不会从 `.mq5` 重新编译。

## GitHub 配置

在仓库的 **Settings → Secrets and variables → Actions** 中添加以下配置：

Secrets：

- `SERVER_USERNAME`：该主机的 SSH 用户；建议使用拥有 MT5 数据目录和终端进程的同一个 Windows 账户。
- `SERVER_PASSWORD`：Windows SSH 用户的登录密码（不是 MT5 交易账户密码）。

Variables：

- `MT5_TERMINAL_EXE`：要重启的 `terminal64.exe` 完整路径。

SSH 用户必须能创建 `C:\Deploy\eaandcbot\SuperEa`，并访问上述 MT5 数据目录和终端进程。

## EA preset startup

Deploy copies SuperEa/xauusd.set unchanged to MQL5/Presets/xauusd.set under the portable installation and verifies SHA256. Preset updates trigger deployment.

Startup uses /portable and /config with superea-startup.ini, selecting Expert=eaandcbot/SuperEa/SuperEa and ExpertParameters=xauusd.set. The startup configuration explicitly sets Symbol=XAUUSDm and Period=H1. MT5 opens a startup chart for that symbol and timeframe and loads SuperEa with xauusd.set. The broker symbol must match exactly. Existing saved charts are not changed; remove any old duplicate SuperEa attachment manually before deployment. The extra startup chart is not saved when MT5 closes and is recreated by this configuration on the next deployment start. Save the account login and enable Algo Trading beforehand.

IsCheckOrderSource and DiffHour have no matching input in the current source. Inputs missing from the preset use EA defaults. The compiled EX5 must match the intended source version.

## 触发方式

- 推送 `main` 或 `develop` 上的 `SuperEa/SuperEa.ex5` 更新时自动部署。
- 在 **Actions → Deploy SuperEa EA to MT5 → Run workflow** 手动部署。

仓库原本忽略所有 `.ex5` 文件；`.gitignore` 已为这个 EA 加了例外。要让 GitHub 上的工作流拿到它，需要把 `SuperEa/SuperEa.ex5` 和工作流文件一起提交。实盘运行前建议先在模拟账户验证。

登录方式与 `deploy-openorders.yml` 一致：Ubuntu + OpenSSH + `sshpass`，复用 `SERVER_USERNAME` 和 `SERVER_PASSWORD` Secrets，连接 `47.93.34.219:22`。SSH 参数与该工作流一致，不需要私钥或 known_hosts Secret。

MT5 使用 `/portable` 模式：工作流从 `MT5_TERMINAL_EXE` 自动取安装目录作为数据目录，无需配置 `MT5_DATA_PATH`。重启时传入 `/portable`，EA 安装到 `<MT5安装目录>\MQL5\Experts\eaandcbot\SuperEa\SuperEa.ex5`。

## MT5 desktop startup

The workflow registers a per-installation SuperEa-MT5 scheduled task using the SSH account with Interactive logon and highest privileges. That same Windows account must already be logged into a desktop session (Remote Desktop may be disconnected, but do not sign out). The SSH account needs permission to register this task. MT5 must have portable-mode write access to its installation directory. The workflow checks for the selected terminal process in a desktop session; EA initialization still needs confirmation in the MT5 Experts log.
