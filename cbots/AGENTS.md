# AGENTS.md

本文件定义本仓库的 AI 开发边界、上下文入口和质量门禁。所有 AI coding agent 在修改本仓库前必须先阅读本文件。

## 1. 仓库定位

本仓库用于沉淀 cTrader 自动化交易相关研发资料与代码，当前重点包括：

- cTrader cBot 研发规范。
- cTrader 自定义指标研发规范。
- `MultiIndicator` 多指标多周期多空显示指标。

本仓库不是生产交易账户配置仓库，不应保存账号、密码、API Key、服务器地址、真实账户截图或任何敏感交易信息。

## 2. 当前结构

```text
.
  AGENTS.md
  README.md
  ctrader-cbot-development.md
  MultiIndicator/
    AGENTS.md
    indicator-development-standard.md
```

## 3. 上下文入口

处理任务前按需阅读：

- cBot 相关任务：先读 `skills/ctrader-cbot-development.md`。
- Python 相关任务：先读 `.skills/python-coding-standard.md`。
- 指标相关任务：先读 `MultiIndicator/indicator-development-standard.md`。
- `MultiIndicator` 子目录内任务：必须同时遵守根目录 `AGENTS.md` 和 `MultiIndicator/AGENTS.md`。

当官方 API 行为不确定时，只参考 cTrader 官方文档：

- https://help.ctrader.com/ctrader-algo/
- https://help.ctrader.com/ctrader-algo/references/

## 4. 全局开发边界

允许：

- 编写和修改 Markdown 研发文档。
- 编写 cTrader cBot、Indicator、Plugin 相关 C# 代码。
- 新增示例、测试计划、参数预设和回测记录模板。
- 在明确任务范围内调整目录结构。

禁止：

- 在未明确要求时编写自动实盘下单逻辑。
- 在指标项目中加入下单、平仓、改单等交易执行代码。
- 在源码中写入密钥、账号、密码、Token、真实账户信息。
- 默认请求文件、网络、系统级权限。
- 引入与 cTrader 无关的大型框架或复杂依赖。
- 为追求回测收益加入隐含马丁、网格、无限加仓或无止损逻辑。

## 5. cTrader 代码标准

默认要求：

- 使用 C#。
- 使用 `cAlgo.API`。
- cBot 继承 `Robot`。
- 指标继承 `Indicator`。
- 默认 `TimeZone = TimeZones.UTC`。
- 默认 `AccessRights = AccessRights.None`。
- 交易类代码必须使用唯一 `Label` 隔离策略订单和仓位。
- 多周期指标不能把当前图表 `index` 直接用于其他周期 `Bars`。

若确实需要 `AccessRights` 提权，必须在 README 或对应文档中说明原因、风险和替代方案。

## 6. 风控边界

涉及交易执行的代码必须具备：

- 每笔订单止损。
- 最大点差过滤。
- 最大持仓数限制。
- 交易量合法化。
- 下单结果检查。
- 错误处理和日志。
- 不误操作其他策略或人工仓位。

未被任务明确要求时，不实现：

- 马丁加仓。
- 网格补仓。
- 无限制加仓。
- 自动实盘部署。
- 新闻行情绕过风控。

## 7. 文档标准

新增文档应包含：

- 目标。
- 适用范围。
- 边界。
- 参数或配置说明。
- 测试或验收门禁。
- 已知限制。
- 风险声明。

文档中涉及 API 的说法应尽量保持可核验，不确定时标注为建议或待验证。

## 8. Git 与同步

修改前：

- 查看 `git status`。
- 不覆盖用户已有改动。
- 不执行 `git reset --hard`、`git checkout --` 等破坏性命令，除非用户明确要求。

提交或同步前：

- 说明将提交哪些文件。
- 确认工作区无无关改动。
- 如本地与远端分叉，先合并或变基，避免强推覆盖远端。

任务提交节奏：

- 每次只领取一个已解锁的开发任务。
- 当前任务完成代码、文档、测试和验收后，必须立即创建一次独立 Git 提交。
- 提交信息必须能够对应当前任务及其交付物。
- 当前任务提交成功后，才能领取并开始下一个任务。
- 不得把多个已完成任务长期堆积在同一次提交中。
- 不得为了提交而把未完成、未验证或仍处于阻塞状态的任务标记为完成。
- 若工作区包含用户的无关改动，只提交当前任务相关文件，不得覆盖或夹带无关改动。

默认禁止强推。

## 9. 质量门禁

文档任务：

- Markdown 结构清晰。
- 文件路径符合任务指定目录。
- 无明显矛盾的技术边界。

cTrader C# 任务：

- 代码应能在 cTrader Algo 中编译。
- 参数必须有合理默认值和边界校验。
- 指标 UI 不应无限创建 Chart 对象。
- 多周期逻辑必须说明已收盘模式和实时模式。
- 交易代码必须检查 `TradeResult` 或等价执行结果。

若本地无法运行 cTrader 编译，应在最终回复中明确说明未能本地编译，并给出人工验证步骤。

## 10. AI 协作方式

执行任务时优先遵循：

1. 先读相关规范文档。
2. 明确本次任务影响范围。
3. 小步修改。
4. 保持 cBot、Indicator、Plugin 边界清晰。
5. 完成后给出修改文件和验证结果。

遇到需求模糊时，优先按保守实现处理；如果可能导致交易风险、数据丢失或远端覆盖，必须先向用户确认。
