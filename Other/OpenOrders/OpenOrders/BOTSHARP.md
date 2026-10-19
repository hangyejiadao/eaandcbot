# BotSharp 对话集成

当前 `/AiAssistant` 的对话使用官方 `BotSharp.Plugin.OpenAI` 5.2.0 及其依赖的 BotSharp Core、Abstraction。项目地址：https://github.com/SciSharp/BotSharp。

## 使用

1. 构建并重启 OpenOrders，登录后打开导航中的 AI 助手。
2. 在“配置管理”中保存或选择现有模型服务：填写兼容 Chat Completions 的地址、模型名称和 API Key。支持根地址、`/v1` 地址以及完整的 `/chat/completions` 地址。
3. 可选择现有 Skill 作为 BotSharp 代理指令；已启用的 MCP 配置会自动发现工具。
4. 选择现有会话可继续聊天。SQLite 配置和历史消息表、会话编号及凭证保护用途保持兼容，无需迁移旧聊天数据。

## 集成边界

- 网站保留 Razor Pages、Cookie 登录和现有配置界面；没有另行部署 BotSharp 的 Svelte 管理端或公开 BotSharp 管理 API。
- `BotSharpRegistration` 注册原生代理、模板渲染、会话状态和模型设置服务。模型配置集合按请求创建，避免多个用户使用相同模型名时串用地址或密钥。
- `BotSharpCompletionProvider` 继承官方提供器，调用其 `PrepareOptions` 完成指令、历史消息和函数定义转换。传输使用官方模型 SDK，补充官方发布版本缺少的取消传递和同轮多个工具调用支持。
- `BotSharpChatService` 负责当前用户归属校验、旧历史读取、MCP 发现与执行及消息持久化。MCP 工具通过唯一别名映射到具体服务，避免多个服务有同名工具时误调用。
- 总处理时间限制为 120 秒，最多八轮模型调用，每轮最多 32 个工具调用。模型传输关闭自动重试，MCP 调用按返回顺序逐个执行，不自动重试交易工具。
- 失败轮次保存为历史中的 `error` 消息；错误提示不回显模型返回的原始正文及凭证。后续模型上下文排除错误消息。
- BotSharp 辅助文件使用 `App_Data/BotSharp`，主配置和会话继续保存在 `App_Data/OpenOrders.db`。

## 验证

执行 `dotnet test ../OpenOrders.Tests/OpenOrders.Tests.csproj`。BotSharp 测试使用真实注册及官方请求转换，模型和 MCP 响应用内存 HTTP 处理器模拟，覆盖历史续聊、加密凭证、Skill、同轮多工具结果对应关系、服务错误及取消。实际模型供应商及真实 MCP 服务仍需使用部署环境的有效配置验证。
