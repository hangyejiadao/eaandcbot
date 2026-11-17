# MT5 MCP 服务（47 服务器）

让 Muse 通过 MCP 协议读取 47 服务器上 MT5 终端的数据（账户、持仓、历史 K 线），
为黄金中长线因子挖掘和后续自动化交易提供真实数据源。

## 架构

```
Muse ──Tailscale 私网──> 47 服务器
                            ├─ MT5 终端（保持打开并登录）
                            └─ MCP 服务 mt5mcp（HTTP，只绑定 Tailscale 网卡 IP:8000）
                                 └─ MetaTrader5 Python 库连接本机终端
```

- MCP 服务用开源包 [mcp-metatrader5-server](https://github.com/Qoyyuum/mcp-metatrader5-server)（版本锁定 0.1.4），
  工具包括 `get_account_info`、`positions_get`、`copy_rates_from_date`、`copy_rates_range` 等，以及下单工具 `order_send`。
- 服务**只监听 Tailscale 网卡地址**，防火墙也只放行 Tailscale 网段（100.64.0.0/10），公网访问不到。
- Muse 侧约定：**默认只用只读工具**（账户/行情/历史）。下单工具不主动调用，除非仓库所有者明确要求。
  如需硬性只读，可把本机终端用**投资者密码（只读密码）**登录。

## 一次性设置（仓库所有者操作）

1. 在 GitHub 仓库 Settings → Secrets and variables → Actions 新增 secret：
   - `TS_AUTHKEY`：Tailscale 授权密钥。获取方式：Tailscale 管理后台 → Settings → Keys →
     Generate auth key（建议关闭 Reusable、或部署完成后在后台吊销该 key）。
   - `SERVER_USERNAME` / `SERVER_PASSWORD` 已存在（OpenOrders 部署在用），无需再加。
2. 在仓库 `.github/workflows/` 下新建 `deploy-mt5-mcp.yml`，内容用随代码一同交付的版本
   （workflow 文件无法通过 API 推送，只能网页端创建这一次；之后改脚本都会自动部署）。
3. 打开 Actions 页，手动运行一次 **Deploy MT5 MCP to Windows Server**（或推送一次 `mt5-mcp/**` 的改动）。

部署完成后，服务器会以设备名 `mt5-server-47` 出现在 Tailscale 网络里。

## 服务器上的运维命令

```powershell
# 查看服务任务状态
Get-ScheduledTask -TaskName MT5McpServer

# 手动重启 MCP 服务
Stop-ScheduledTask -TaskName MT5McpServer; Start-ScheduledTask -TaskName MT5McpServer

# 查看本机 Tailscale 地址（MCP 就监听在这个地址的 8000 端口）
& 'C:\Program Files\Tailscale\tailscale.exe' ip -4

# 安装目录
C:\Apps\Mt5Mcp
```

## 前提与注意事项

- **MT5 终端必须在本机保持打开并登录账户**，MCP 通过 Python 库连接正在运行的终端；
  终端关了，MCP 还在但读不到数据。
- MCP 服务由计划任务在**登录用户会话**中启动（与终端同会话），服务器重启后需有一次登录触发；
  若管理员账户设置了自动登录则无感。
- 安装脚本在无 Python 时会自动安装 Python 3.12.7；Tailscale 入网使用 `--accept-dns=false`，
  不修改本机 DNS，不影响 OpenOrders 等现有服务。
