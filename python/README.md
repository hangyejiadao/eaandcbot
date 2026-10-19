# MT5 Python Engine

位置：`D:\mt5\MQL5\Experts\eaandcbot\python`

## 当前可运行能力

- 统一 `Strategy` 基类和生命周期。
- `backtest` / `live` 运行模式工厂。
- CSV Bar 数据源。
- 市价单、限价单、止损单、撤单。
- 净持仓和对冲持仓基础模型。
- 品种规格、手数校验、点差、滑点和佣金基础字段。
- 账户余额、浮动盈亏和持仓状态。
- `MetaTrader5` 实盘连接、行情价读取、下单和持仓查询适配器。

## 示例

```python
from mt5_engine.factory import create_engine
from mt5_engine.strategy import Strategy

class MyStrategy(Strategy):
    def on_bar(self, bar):
        if self.ctx is None:
            return
        # self.ctx.broker.send_order(...)

engine = create_engine(
    "backtest",
    feed=feed,
    strategy=MyStrategy(),
    symbol="EURUSD",
    timeframe="M15",
)
result = engine.runtime.run()
```

## 实盘模式

```python
engine = create_engine("live", mt5_kwargs={})
```

实盘模式要求本机已启动 MT5 终端，并安装 Python `MetaTrader5` 包。真实账户参数、交易权限、品种规格和经纪商规则需要在实盘适配器中继续对齐。

## 开发状态

完整兼容 MT5 Strategy Tester 仍需继续实现：真实 Tick 数据、四种建模模式、多品种事件合并、交易时段、保证金和强平、隔夜利息、完整挂单撮合、优化/前向测试、可视化回放及差异报告。详细规范见 `docs/开发文档.md`。

## Qt 回测界面

安装可选依赖：

```bash
pip install PySide6 matplotlib
```

统一 Qt 引擎入口同时提供“回测”和“实盘”两个页面。启动后可以选择 CSV K 线文件运行回测，也可以连接本机 MT5 终端监控实盘持仓：

```python
python run_qt.py my_strategy:MyStrategy
```

也可以在 Python 中启动：

```python
from mt5_engine.qt_app import run_qt
from my_strategy import MyStrategy

if __name__ == "__main__":
    run_qt(MyStrategy)
```

CSV 至少需要 `time,open,high,low,close` 列，也可以提供 `volume` 和 `spread`。`time` 使用 ISO 8601 格式，例如 `2026-01-02T09:30:00+00:00`。
