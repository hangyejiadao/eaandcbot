# MCP 调用测试器

在项目目录执行：

```powershell
dotnet run --project .\McpTester\McpTester.csproj -- --config .\.mcp.json
dotnet run --project .\McpTester\McpTester.csproj -- --config .\.codex\config.toml --server metaeditor
```

程序按配置中的 `type` 选择传输方式：

- `http`：发送 JSON-RPC `initialize`、`notifications/initialized`、`tools/list`，并自动传递 `Mcp-Session-Id`。
- `sse`：读取 SSE 返回的 POST endpoint，再发送 `initialize`。
- `stdio`：启动 `command`，通过标准输入输出发送 JSON-RPC `initialize`。

认证 header 只从配置读取，不会在输出中打印其值。
