# cTrader cBot 研发文档

> 适用对象：使用 cTrader Algo 开发、测试、优化和发布 cBot 的研发团队或个人开发者。
>
> 最后校准日期：2026-07-18。API 细节以 cTrader 官方文档为准。

## 1. 文档目标

本文档用于规范 cTrader cBot 的完整研发流程，覆盖策略需求、项目结构、编码规范、风险控制、回测优化、上线门禁和运维监控。

本仓库内任何 cBot 新增、修改、重构或代码审查任务，在开始编码前都必须阅读本文件；编码完成后必须逐项执行第 12.2 节检查清单和第 13 节发布门禁。任务紧急、仅修改单个方法或只调整一个参数时也不得跳过。若任务要求与本文冲突，应先明确冲突和风险，不得静默绕过规范。

仓库根目录的 `Directory.Build.targets` 会在 Windows 环境执行 `tools/Validate-CBotStandards.ps1`。任何包含 `[Robot]` 的 .NET 项目在构建时都会自动检查方法 XML 注释、参数 XML 注释、中文参数显示名和中文分组。该自动门禁用于降低对人工记忆和上下文读取的依赖；自动检查通过后仍需遵守本文其余风控、测试和发布规范。

cBot 是运行在 cTrader Algo 中的自动交易机器人，可根据预设规则分析市场、执行交易和管理风险。cTrader Windows 和 Mac 支持使用 C# 或 Python 开发 cBot；同一套 Algo API 可用于构建、测试和优化策略。生产研发建议优先使用 C#，原因是生态成熟、类型约束清晰、示例与历史资料更多。

## 2. 基本概念

### 2.1 cTrader Algo

cTrader Algo 是 cTrader 内用于构建、测试和运行自动交易策略、指标和插件的模块。常见算法类型包括：

- cBot：自动交易策略，用于开仓、平仓、管理仓位和风控。
- Custom Indicator：自定义指标，用于图表分析和信号计算。
- Desktop Plugin：桌面插件，用于扩展平台界面或集成外部服务。

### 2.2 cBot 实例

一个 cBot 可以启动多个实例。每个实例拥有独立参数、交易品种、周期、账户和运行状态。

研发时必须假设同一个 cBot 会被同时运行在不同品种、不同周期或不同账户上，因此不得使用不带隔离规则的全局状态。

### 2.3 本地实例与云实例

cTrader Web、Mobile、Windows、Mac 均可运行云实例；Windows 和 Mac 还可运行本地实例。涉及文件、外部网络、环境变量或本地资源时，必须明确实例运行环境。

## 3. 技术选型

| 项目 | 建议 |
| --- | --- |
| 语言 | C# 优先；Python 可用于快速原型 |
| 主要命名空间 | `cAlgo.API` |
| 基类 | `Robot` |
| 元数据标记 | `[Robot(...)]` |
| 时间基准 | 默认使用 `TimeZones.UTC` |
| 权限 | 默认 `AccessRights.None`，仅在确有需要时提升 |
| 信号触发 | 趋势/形态策略优先使用 `OnBarClosed()`；高频响应策略才使用 `OnTick()` |
| 交易标签 | 每个 cBot 必须使用唯一 `Label` |

## 4. 项目结构建议

单个 cBot 建议使用以下逻辑分层：

```text
MyStrategy/
  MyStrategy.cs              # cBot 主入口
  README.md                  # 策略说明
  CHANGELOG.md               # 版本变更
  backtests/                 # 回测报告
  presets/                   # 参数集，例如 .cbotset
  docs/
    risk-model.md            # 风控模型说明
    strategy-spec.md         # 策略规则说明
```

如果平台仅允许在 cTrader 内部管理源码，也应在外部 Git 仓库中保留同名代码、参数、回测报告和版本记录。

## 5. cBot 生命周期

cBot 的核心生命周期由以下方法组成：

| 方法 | 触发时机 | 常见用途 |
| --- | --- | --- |
| `OnStart()` | 实例启动时 | 初始化指标、参数校验、注册事件、打印启动信息 |
| `OnTick()` | 每次价格 tick 更新 | 实时风控、移动止损、高频进出场逻辑 |
| `OnBar()` | 新 bar 生成时 | 基于当前新 bar 的逻辑 |
| `OnBarClosed()` | 新 bar 出现时，对上一根已收盘 bar 执行 | 避免未收盘 K 线重绘，适合大多数策略 |
| `OnError(Error error)` | 交易操作报错时 | 记录错误、停止交易、触发保护 |
| `OnStop()` | 实例停止时 | 清理状态、输出统计 |

研发原则：

- 交易信号尽量基于已收盘 K 线，减少重绘和盘中噪声。
- `OnTick()` 中只放必须实时执行的逻辑，例如止损保护、浮亏保护、追踪止损。
- `OnStart()` 必须执行参数合法性检查，不合法时打印原因并停止 cBot。
- `OnError()` 不允许只打印一句日志后忽略，应按错误类型决定是否停止交易。

## 6. 参数设计规范

所有可调参数必须通过 `[Parameter]` 暴露，避免硬编码。

建议参数分类：

- 交易方向：只做多、只做空、双向。
- 交易时段：允许开仓时间、禁止交易时间。
- 风控参数：每笔风险比例、固定手数、最大持仓数、最大日亏损。
- 信号参数：均线周期、ATR 周期、突破窗口、过滤条件。
- 出场参数：止损、止盈、移动止损、反向信号平仓。
- 运行保护：最大点差、最小保证金水平、异常后是否停止。

参数命名应表达业务含义，不使用 `Param1`、`Value2` 之类名称。

## 7. 交易与仓位模型

### 7.1 标签隔离

每个 cBot 必须使用唯一交易标签：

```csharp
private const string Label = "EAHubs.TrendBreakout.v1";
```

查询仓位、挂单、平仓和取消订单时，必须同时匹配：

- `Label`
- `SymbolName`
- 必要时匹配 `TradeType`

这样可以避免误操作其他策略或人工仓位。

### 7.2 开仓前检查

每次开仓前必须检查：

- 当前是否在允许交易时段。
- 点差是否超过阈值。
- 当前品种是否已有同方向仓位。
- 当前持仓数是否超过上限。
- 账户权益、保证金水平是否满足要求。
- 当日亏损是否触发熔断。
- 订单量是否符合品种最小/最大/步进规则。

### 7.3 风险计算

建议优先使用固定风险比例模型：

```text
单笔风险金额 = Account.Equity * RiskPercent / 100
交易量 = 单笔风险金额 / 止损距离对应的每单位风险
```

注意事项：

- 交易量必须按 `Symbol` 的规则标准化。
- 止损距离不能为 0。
- 风险比例应有上限，实盘建议单笔风险不超过账户权益的 0.25% 到 2%。
- 不建议默认启用马丁、网格加仓或无限补仓；若策略包含这些机制，必须单独写明爆仓边界。

## 8. 策略研发流程

### 8.1 需求说明

每个 cBot 开发前必须有策略说明文档，至少包含：

- 策略名称与版本。
- 交易市场和品种。
- 推荐周期。
- 入场条件。
- 出场条件。
- 止损止盈规则。
- 仓位管理规则。
- 禁止交易场景。
- 策略失效条件。
- 回测数据范围。

### 8.2 原型开发

原型阶段目标是验证逻辑正确性，不追求参数最优。

交付物：

- 可编译 cBot。
- 关键参数可配置。
- 可输出信号日志。
- 至少一份基础回测报告。

### 8.3 稳定化开发

稳定化阶段补齐风控和异常处理：

- 增加点差过滤。
- 增加交易时段过滤。
- 增加最大持仓数限制。
- 增加日亏损熔断。
- 增加重复下单保护。
- 增加异常日志。
- 增加参数边界检查。

### 8.4 优化阶段

优化不得只追求最高收益，应同时观察：

- 最大回撤。
- 回撤持续时间。
- Profit Factor。
- 胜率与盈亏比关系。
- 交易次数是否足够。
- 不同年份、不同市场环境下是否稳定。
- 参数附近区域是否平滑，而不是单点最优。

## 9. 回测与优化规范

### 9.1 回测最低要求

每次准备发布前，至少完成：

- 样本内回测。
- 样本外回测。
- 不同市场阶段回测。
- 参数敏感性测试。
- 点差和手续费压力测试。
- 至少一个相邻品种或相邻周期验证。

### 9.2 避免过拟合

以下情况必须标记为高风险：

- 参数非常精细，例如周期必须为 37 而 36、38 都明显失效。
- 交易次数过少但收益曲线过于漂亮。
- 只在单一历史区间表现好。
- 回测收益主要来自少数极端行情。
- 修改参数后收益大幅塌陷。

### 9.3 Walk-forward 建议

建议采用滚动验证：

```text
训练区间 A -> 验证区间 B
训练区间 B -> 验证区间 C
训练区间 C -> 验证区间 D
```

只有多个验证区间都能保持可接受表现，才进入模拟盘。

## 10. 编码规范

### 10.1 注释与参数命名强制规范

以下规则属于代码提交和发布的强制门禁，不是可选建议：

- 每个 cTrader 参数属性都必须有 XML `<summary>` 注释，说明参数用途、单位和关键边界。
- 每个类、record、struct 和枚举都必须有 XML `<summary>` 注释；带位置参数的 record 必须为每个位置参数添加 XML `<param>` 注释。
- 每个方法都必须有 XML `<summary>` 注释，包括 `OnStart()`、`OnTick()`、`OnBarClosed()`、`OnError()`、`OnStop()`、事件处理器、构造函数和所有私有辅助方法。
- 有入参的方法必须为每个入参添加 XML `<param>` 注释。
- 有返回值的方法必须添加 XML `<returns>` 注释；返回值含义显而易见也不能省略。
- `<summary>` 使用多行完整描述，说明业务目的、边界和副作用；需要引用相关成员时使用 `<see cref="..."/>`，例如“使用前必须调用 `<see cref="Validate"/>`”。
- cTrader `[Parameter]` 的显示名称必须使用中文，`Group` 分组名称也必须使用中文。
- 参数显示名称必须包含必要单位，例如“最大点差(pip)”“单笔风险百分比”“交易时段开始(UTC)”。
- C# 属性名、方法名和局部变量名保持英文 PascalCase/camelCase，禁止为了界面中文化而使用中文代码标识符。
- 注释必须说明业务目的、边界或副作用，不得使用“设置值”“执行方法”等无信息量描述。
- 修改方法签名、参数含义或单位时，必须同步更新 XML 注释、README 参数表和参数预设。

正确示例：

```csharp
/// <summary>
/// 实验 cBot 的完整运行配置：策略参数、固定风险、点差/保证金/回撤/连亏门槛与回测重放窗口。
/// 使用前必须调用 <see cref="Validate"/>。
/// </summary>
/// <param name="Strategy">策略形态与入场退出参数。</param>
/// <param name="RiskPerTradePercent">单笔风险占账户权益的百分比，冻结上限 2%。</param>
/// <param name="MaximumSpreadPips">开仓允许的最大点差（pip）。</param>
/// <param name="DailyLossLimitPercent">每日亏损上限百分比，触发后停止新开仓。</param>
/// <param name="MaximumConsecutiveLosses">最大连续亏损笔数，触发后停止新开仓。</param>
/// <param name="MinimumMarginLevelPercent">开仓要求的最低保证金水平（百分比）。</param>
/// <param name="MaximumStopAtr">硬止损距离的 ATR 倍数上限。</param>
/// <param name="MaximumHoldingBars">最大持仓 K 线数，超过后触发时间退出。</param>
/// <param name="ReplayBars">启动时用于信号重放的历史 K 线数量。</param>
public sealed record ExperimentalBotSettings(...);

/// <summary>
/// 判断当前点差是否低于策略允许的绝对上限。
/// </summary>
/// <param name="maxSpreadPips">允许的最大点差，单位为 pip。</param>
/// <returns>当前点差未超过上限时返回 true。</returns>
private bool IsSpreadAllowed(double maxSpreadPips)
{
    return (Symbol.Ask - Symbol.Bid) / Symbol.PipSize <= maxSpreadPips;
}
```

禁止示例：

```csharp
[Parameter("Risk Percent", DefaultValue = 1.0)]
public double RiskPercent { get; set; }

// Check spread
private bool Check(double value)
{
    return true;
}
```

提交前至少执行以下静态检查：

```powershell
# 不应输出以英文字母开头的参数显示名
rg -n '\[Parameter\("[A-Za-z]' . -g '*.cs'

# 人工检查所有类/record/枚举和方法声明前是否具有 XML summary，并检查 param/returns 是否完整
rg -n '\b(public|private|protected|internal)\s+(static\s+)?[A-Za-z_<].*\(' . -g '*.cs'
```

静态搜索不能代替人工审查。多行方法签名、表达式成员、构造函数、record 位置参数和事件处理器仍需逐项检查。

仓库内 cBot 项目执行 `dotnet build` 时会自动运行同类校验。违规代码会使构建失败，因此不得通过删除 `Directory.Build.targets`、跳过校验目标或修改脚本以放宽规则。

### 10.2 基础模板

```csharp
using cAlgo.API;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class SampleRiskControlledBot : Robot
    {
        private const string Label = "EAHubs.SampleRiskControlledBot.v1";

        /// <summary>单笔交易允许承担的账户权益风险百分比。</summary>
        [Parameter("单笔风险百分比", DefaultValue = 1.0, MinValue = 0.1, MaxValue = 5.0, Group = "风险控制")]
        public double RiskPercent { get; set; }

        /// <summary>允许开仓的绝对最大点差，单位为 pip。</summary>
        [Parameter("最大点差(pip)", DefaultValue = 2.0, MinValue = 0.1, MaxValue = 100.0, Group = "风险控制")]
        public double MaxSpreadPips { get; set; }

        /// <summary>校验参数并初始化 cBot 运行状态。</summary>
        protected override void OnStart()
        {
            if (RiskPercent <= 0)
            {
                Print("Invalid RiskPercent. cBot stopped.");
                Stop();
                return;
            }

            Print("{0} started on {1} {2}", Label, SymbolName, TimeFrame);
        }

        /// <summary>在 K 线收盘后检查风控并处理已收盘信号。</summary>
        protected override void OnBarClosed()
        {
            if (!CanOpenNewPosition())
                return;

            // Strategy signal logic goes here.
        }

        /// <summary>处理必须基于实时报价执行的保护逻辑。</summary>
        protected override void OnTick()
        {
            // Real-time protective logic goes here.
        }

        /// <summary>记录 cTrader 返回的交易错误。</summary>
        /// <param name="error">交易操作产生的错误。</param>
        protected override void OnError(Error error)
        {
            Print("Trade error: {0}", error);
        }

        /// <summary>输出停止日志并清理事件或运行状态。</summary>
        protected override void OnStop()
        {
            Print("{0} stopped.", Label);
        }

        /// <summary>检查当前点差是否满足新开仓条件。</summary>
        /// <returns>当前点差不超过参数上限时返回 true。</returns>
        private bool CanOpenNewPosition()
        {
            var spreadPips = (Symbol.Ask - Symbol.Bid) / Symbol.PipSize;
            if (spreadPips > MaxSpreadPips)
                return false;

            return true;
        }
    }
}
```

### 10.3 日志规范

必须记录：

- 启动参数。
- 入场信号原因。
- 下单结果。
- 平仓原因。
- 错误信息。
- 熔断触发原因。

不建议在每个 tick 打印日志，避免影响性能和可读性。

### 10.4 异常处理

交易操作必须检查结果，不要默认认为下单成功。

建议处理：

- 订单被拒绝。
- 市场关闭。
- 价格变化。
- 保证金不足。
- 参数不合法。
- API 限速。

## 11. 安全与权限

默认使用：

```csharp
[Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
```

只有当 cBot 确实需要访问文件、网络或其他外部资源时，才提升权限。提升权限必须在 README 中解释原因。

禁止事项：

- 在源码中写入账号、密码、API Key。
- 未经说明访问外部网络。
- 未经说明读写本地文件。
- 将不同账户、不同策略的状态混在同一文件中。

## 12. AI 辅助研发规范

使用 AI 或 vibe coding 开发 cBot 时，必须提供清晰边界和门禁。

### 12.1 推荐提示词

```text
你是 cTrader cBot C# 开发助手。

目标：
实现一个基于已收盘 K 线的趋势突破 cBot。

边界：
- 使用 cAlgo.API。
- 只写 C# cBot，不写指标和插件。
- 默认 TimeZones.UTC，AccessRights.None。
- 不使用马丁、不使用网格、不加仓。
- 只能操作 Label 匹配且 SymbolName 相同的仓位。
- 每个方法必须有 XML summary；有入参或返回值时必须包含 param/returns。
- 每个 cTrader 参数属性必须有 XML summary。
- Parameter 显示名称和 Group 分组名称必须使用中文，单位必须明确。
- C# 方法名、属性名和变量名保持英文，不使用中文代码标识符。

风控：
- 单笔风险按 Account.Equity 的百分比计算。
- 开仓前检查最大点差、最大持仓数、交易时段。
- 每笔订单必须设置止损。
- 触发最大日亏损后停止开新仓。

门禁：
- 代码必须可编译。
- 参数必须有 MinValue/MaxValue 或代码级校验。
- 参数和方法的 XML 注释必须完整。
- cTrader 参数显示名和分组必须全部为中文。
- 下单结果必须检查。
- OnError 必须记录错误。
- 给出回测建议和过拟合风险说明。
```

### 12.2 AI 输出检查清单

AI 生成代码后必须人工检查：

- 是否误用未收盘 K 线。
- 是否会重复下单。
- 是否可能平掉人工仓位。
- 是否遗漏止损。
- 是否交易量计算错误。
- 是否忽略点差、手续费、滑点。
- 是否包含隐含马丁或无限加仓。
- 是否需要了不必要权限。
- 是否每个方法都有 XML `<summary>` 注释。
- 是否每个方法入参都有 XML `<param>` 注释。
- 是否每个非 void 方法都有 XML `<returns>` 注释。
- 是否每个 `[Parameter]` 属性都有 XML `<summary>` 注释。
- 是否所有参数显示名和 `Group` 分组名称均为中文。
- 参数显示名是否注明百分比、pip、UTC、K 线数等必要单位。

## 13. 发布门禁

发布前必须满足：

- 代码可编译。
- 参数说明完整。
- 所有方法和参数属性的 XML 注释完整且与代码行为一致。
- 所有 cTrader 参数显示名和分组名称均为中文。
- README 中的中文参数名称、默认值和单位与源码一致。
- 回测报告已保存。
- 至少完成样本外测试。
- 模拟盘运行不少于预设观察期。
- 实盘默认小资金、小风险启动。
- 版本号、Label、README 已更新。
- 已知风险已记录。

### 13.1 单任务提交门禁

- AI 每次只能领取一个满足前置条件的任务。
- 一个任务只有在代码、文档、测试和验收证据齐全后才视为完成。
- 每完成一个任务必须立即创建一次独立 Git 提交，不得等待多个任务完成后合并提交。
- Git 提交信息必须明确反映任务目标，提交内容只能包含该任务相关文件。
- 当前任务提交成功后，才允许把下一个任务状态改为“进行中”并开始编码。
- 未通过测试、验收失败或仍有阻塞条件的任务不得以“完成任务”的名义提交；允许提交明确标注为修复、实验或失败证据的阶段性工作，但不得因此解锁后续任务。
- 提交前必须再次执行 `git status`、相关构建和测试，并确认没有账户信息、Token、历史行情文件或模型二进制被误提交。

建议版本流程：

```text
v0.1 原型验证
v0.2 风控补齐
v0.3 回测优化
v0.4 模拟盘验证
v1.0 小资金实盘
v1.1 稳定迭代
```

## 14. 运维监控

实盘运行后需要持续观察：

- 是否正常启动和停止。
- 是否存在连续报错。
- 是否出现异常滑点。
- 是否触发风控熔断。
- 是否偏离回测预期。
- 是否在非预期时间开仓。
- 是否在市场流动性差时频繁交易。

建议每日记录：

```text
日期：
账户：
cBot 版本：
品种/周期：
交易次数：
净盈亏：
最大浮亏：
异常日志：
是否继续运行：
```

## 15. 风险声明

cBot 自动交易不能保证盈利。历史回测不代表未来表现。任何策略上线前都必须经过充分测试，并以可承受损失的资金规模运行。

特别注意：

- 杠杆会放大亏损。
- 回测无法完全复现实盘滑点和流动性。
- 新闻行情可能导致止损滑穿。
- 参数过度优化会导致实盘失效。
- 平台、经纪商、服务器和网络状态都可能影响执行。

## 16. 官方资料

- cTrader cBots 介绍：https://help.ctrader.com/cbots/
- cTrader Algo cBot 文档：https://help.ctrader.com/ctrader-algo/documentation/cbots/
- cBot 生命周期：https://help.ctrader.com/ctrader-algo/how-tos/cbots/cbot-lifecycle/
- Bar 事件说明：https://help.ctrader.com/ctrader-algo/documentation/cbots/cbot-bar-events/
- Robot API 参考：https://help.ctrader.com/ctrader-algo/references/General/Robot/
- RobotAttribute API 参考：https://help.ctrader.com/ctrader-algo/zh/references/Attributes/RobotAttribute/
- cTrader CLI：https://help.ctrader.com/ctrader-algo/documentation/ctrader-cli/
