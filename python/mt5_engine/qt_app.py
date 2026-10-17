"""Unified Qt application for selecting a strategy and running backtest/live mode."""
from __future__ import annotations
import importlib.util, inspect, sys
from pathlib import Path
from typing import Callable
from .data.csv import CsvDataFeed
from .factory import create_engine
from .strategy import Strategy

def run_qt(strategy_factory: Callable[[], object] | None = None) -> int:
    try:
        from PySide6.QtCore import QTimer
        from PySide6.QtWidgets import QApplication, QFileDialog, QFormLayout, QHBoxLayout, QLabel, QLineEdit, QMainWindow, QMessageBox, QPushButton, QTabWidget, QTableWidget, QTableWidgetItem, QVBoxLayout, QWidget, QComboBox
        from matplotlib.backends.backend_qtagg import FigureCanvasQTAgg
        from matplotlib.figure import Figure
    except ImportError as exc:
        raise RuntimeError("请安装依赖：pip install PySide6 matplotlib MetaTrader5") from exc

    class Window(QMainWindow):
        def __init__(self):
            super().__init__(); self.setWindowTitle("MT5 Python Qt Engine"); self.resize(1400, 900)
            self.feed = CsvDataFeed("."); self.strategy_factories = {}
            if strategy_factory: self.strategy_factories[getattr(strategy_factory, "__name__", "启动策略")] = strategy_factory
            self.live_engine = None; self.live_timer = QTimer(self); self.live_timer.timeout.connect(self.refresh_live)
            tabs = QTabWidget(); self.setCentralWidget(tabs); tabs.addTab(self._backtest_tab(), "回测"); tabs.addTab(self._live_tab(), "实盘")

        def _strategy_row(self, form):
            self.strategy_box = QComboBox(); self.strategy_box.addItems(list(self.strategy_factories) or ["未选择策略"]); pick = QPushButton("加载策略"); pick.clicked.connect(self.load_strategy)
            row = QHBoxLayout(); row.addWidget(self.strategy_box); row.addWidget(pick); form.addRow("策略", row)

        def _backtest_tab(self):
            w = QWidget(); box = QVBoxLayout(w); form = QFormLayout(); box.addLayout(form); self._strategy_row(form)
            self.source = QComboBox(); self.source.addItems(["CSV 文件", "MT5 历史数据"]); self.source.currentIndexChanged.connect(self.source_changed); form.addRow("数据源", self.source)
            self.csv = QLineEdit(); choose = QPushButton("选择 CSV"); choose.clicked.connect(self.choose_csv); row = QHBoxLayout(); row.addWidget(self.csv); row.addWidget(choose); form.addRow("K线文件", row); self.csv_row = row
            self.symbol = QLineEdit("EURUSD"); form.addRow("品种", self.symbol); self.tf = QComboBox(); self.tf.addItems(["M1", "M2", "M3", "M4", "M5", "M6", "M10", "M12", "M15", "M20", "M30", "H1", "H2", "H3", "H4", "H6", "H8", "H12", "D1", "W1", "MN1"]); form.addRow("周期", self.tf)
            self.count = QLineEdit("5000"); form.addRow("K线数量", self.count)
            run = QPushButton("运行回测"); run.clicked.connect(self.run_backtest); form.addRow(run); self.bt_status = QLabel("等待运行"); box.addWidget(self.bt_status)
            self.fig = Figure(figsize=(10, 6)); self.canvas = FigureCanvasQTAgg(self.fig); box.addWidget(self.canvas, 1); self.table = QTableWidget(0, 6); self.table.setHorizontalHeaderLabels(["ID", "方向", "类型", "状态", "手数", "成交价"]); box.addWidget(self.table); return w

        def _live_tab(self):
            w = QWidget(); box = QVBoxLayout(w); form = QFormLayout(); box.addLayout(form)
            self.live_strategy_box = QComboBox(); self.live_strategy_box.addItems(list(self.strategy_factories) or ["未选择策略"]); pick = QPushButton("加载策略"); pick.clicked.connect(self.load_strategy); row = QHBoxLayout(); row.addWidget(self.live_strategy_box); row.addWidget(pick); form.addRow("策略", row)
            self.live_symbol = QLineEdit("EURUSD"); form.addRow("品种", self.live_symbol); connect = QPushButton("连接 MT5 并启动实盘"); connect.clicked.connect(self.start_live); stop = QPushButton("停止实盘"); stop.clicked.connect(self.stop_live); row = QHBoxLayout(); row.addWidget(connect); row.addWidget(stop); form.addRow(row)
            self.live_status = QLabel("未连接"); box.addWidget(self.live_status); self.positions = QTableWidget(0, 5); self.positions.setHorizontalHeaderLabels(["票号", "品种", "方向", "手数", "开仓价"]); box.addWidget(self.positions, 1); return w

        def load_strategy(self):
            path, _ = QFileDialog.getOpenFileName(self, "选择策略 Python 文件", "", "Python (*.py)")
            if not path: return
            try:
                spec = importlib.util.spec_from_file_location("user_strategy", path); module = importlib.util.module_from_spec(spec); spec.loader.exec_module(module)
                found = {name: cls for name, cls in inspect.getmembers(module, inspect.isclass) if issubclass(cls, Strategy) and cls is not Strategy}
                if not found: raise ValueError("文件中没有继承 Strategy 的策略类")
                self.strategy_factories.update(found)
                for combo in (self.strategy_box, self.live_strategy_box): combo.clear(); combo.addItems(list(self.strategy_factories)); combo.setCurrentText(next(iter(found)))
                self.bt_status.setText(f"已加载策略：{', '.join(found)}")
            except Exception as exc: QMessageBox.critical(self, "策略加载失败", str(exc))

        def selected_factory(self, combo):
            factory = self.strategy_factories.get(combo.currentText())
            if not factory: raise ValueError("请先加载一个策略")
            return factory

        def choose_csv(self):
            path, _ = QFileDialog.getOpenFileName(self, "选择 K线 CSV", "", "CSV (*.csv)");
            if path: self.csv.setText(path)

        def source_changed(self, index):
            self.csv.setEnabled(index == 0)


        def run_backtest(self):
            try:
                symbol, timeframe = self.symbol.text().strip(), self.tf.currentText()
                if self.source.currentIndex() == 0:
                    path = Path(self.csv.text().strip())
                    if not path.exists(): QMessageBox.warning(self, "错误", "请选择有效 CSV"); return
                    bars = self.feed.load_bars(symbol, timeframe, path)
                else:
                    bars = self.feed.load_mt5_bars(symbol, timeframe, int(self.count.text() or 5000))
                engine = create_engine("backtest", feed=self.feed, strategy=self.selected_factory(self.strategy_box)(), symbol=symbol, timeframe=timeframe); result = engine.runtime.run(); self.draw(bars, result); self.table.setRowCount(0)
                for order in result.orders:
                    row = self.table.rowCount(); self.table.insertRow(row); values = [order.id[:8], order.request.side.value, order.request.order_type.value, order.status.value, str(order.request.volume), "" if order.fill_price is None else str(order.fill_price)]
                    for col, value in enumerate(values): self.table.setItem(row, col, QTableWidgetItem(value))
                self.bt_status.setText(f"完成：{len(bars)} 根K线，{len(result.trades)} 笔成交")
            except Exception as exc: QMessageBox.critical(self, "回测失败", str(exc))

        def draw(self, bars, result):
            import matplotlib.dates as mdates
            from .enums import Side
            self.fig.clear(); ax = self.fig.add_subplot(111); xs = [bar.time for bar in bars]; width = .0005 if len(xs) < 2 else .7 * (mdates.date2num(xs[1]) - mdates.date2num(xs[0]))
            for bar in bars:
                x = mdates.date2num(bar.time); color = "#18a558" if bar.close >= bar.open else "#d64545"; ax.vlines(x, bar.low, bar.high, color=color); ax.bar(x, abs(bar.close - bar.open), bottom=min(bar.open, bar.close), width=width, color=color)
            for side, marker, color, label in [(Side.BUY, "^", "#00a878", "买入"), (Side.SELL, "v", "#e63946", "卖出")]:
                trades = [trade for trade in result.trades if trade.side == side]
                if trades: ax.scatter([trade.time for trade in trades], [trade.price for trade in trades], marker=marker, color=color, label=label)
            ax.xaxis_date(); ax.grid(alpha=.25); ax.legend(); self.canvas.draw()

        def start_live(self):
            try:
                self.live_strategy = self.selected_factory(self.live_strategy_box)(); self.live_engine = create_engine("live"); self.live_timer.start(1000); self.live_status.setText(f"已连接 MT5，实盘策略：{type(self.live_strategy).__name__}")
            except Exception as exc: QMessageBox.critical(self, "连接失败", str(exc))

        def stop_live(self):
            self.live_timer.stop();
            if self.live_engine and hasattr(self.live_engine.broker, "shutdown"): self.live_engine.broker.shutdown()
            self.live_engine = None; self.live_status.setText("已停止")

        def refresh_live(self):
            if not self.live_engine: return
            try:
                rows = self.live_engine.broker.positions(self.live_symbol.text().strip()); self.positions.setRowCount(0)
                for position in rows:
                    row = self.positions.rowCount(); self.positions.insertRow(row)
                    for col, value in enumerate([position.id, position.symbol, position.side.value, str(position.volume), str(position.entry_price)]): self.positions.setItem(row, col, QTableWidgetItem(value))
            except Exception as exc: self.live_status.setText(f"监控失败：{exc}")

    app = QApplication.instance() or QApplication(sys.argv); window = Window(); window.show(); return app.exec()
