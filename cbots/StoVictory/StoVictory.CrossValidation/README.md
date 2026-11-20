# Sto Victory Cross Validation

## 目标

复用 `StoVictory.Core` 冻结回测引擎，对照 cTrader JSON 回测报告，生成不包含账户认证信息的 T6.1 逐笔差异报告。

## 使用方式

```powershell
dotnet run --project StoVictory.CrossValidation -c Release -- `
  Data/raw/EURUSD_H1_2018_2025.csv `
  Backtests/reports/C4.1-corrected-authorized-candidate.json `
  <ctrader-report.json> `
  Backtests/reports/T6.1-ctrader-cross-validation.json
```

## 输出

- 离线与平台汇总。
- 年度交易数。
- 精确入场与退出匹配。
- 未匹配交易。
- 固定 30 笔审计样本。
- 去敏的平台一致性门禁结论。

## 边界

- 不输出 cTrader ID、密码文件、账户号或原始平台环境字段。
- 不读取 2025 交易表现。
- 不把工程一致性结论解释为策略收益有效性。
