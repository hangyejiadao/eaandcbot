"""Interactive Qt backtest chart.

Install the optional UI dependencies with::

    pip install PySide6 matplotlib

The window accepts an existing feed and strategy factory, so it does not make
the engine depend on a particular strategy implementation.
"""
from __future__ import annotations

import importlib
import sys
from datetime import datetime
from pathlib import Path
from typing import Callable

from ..data.csv import CsvDataFeed
from ..factory import create_engine
from ..models import Bar, BacktestResult, Side


def _qt_imports():
    try:
        from PySide6.QtCore import QDateTime, Qt
        from PySide6.QtWidgets import (
            QApplication, QDateTimeEdit, QFileDialog, QFormLayout, QHBoxLayout,
            QLabel, QLineEdit, QMainWindow, QMessageBox, QPushButton, QSplitter,
            QTableWidget, QTableWidgetItem, QVBoxLayout, QWidget, QComboBox,
        )
        from matplotlib.backends.backend_qtagg import FigureCanvasQTAgg
        from matplotlib.figure import Figure
    except ImportError as exc:
        raise RuntimeError("Qt 界面需要安装 PySide6 和 matplotlib：pip install PySide6 matplotlib") from exc
    return locals()


class BacktestWindow:
    """Qt window that runs a backtest and overlays trades on OHLC bars."""

    def __init__(self, strategy_factory: Callable[[], object], *, feed: CsvDataFeed | None = None):
        q = _qt_imports()
        self._q = q
        self.app = q["QApplication"].instance() or q["QApplication"](sys.argv)
        self.window = q["QMainWindow"]()
        self.window.setWindowTitle("MT5 Python 回测 - K线与订单")
        self.window.resize(1280, 800)
        self.strategy_factory = strategy_factory
        self.feed = feed or CsvDataFeed(".")
        self.bars: list[Bar] = []
        self.result: BacktestResult | None = None
        self._build()

    def _build(self):
        q = self._q
        root = q["QWidget"](); self.window.setCentralWidget(root)
        outer = q["QVBoxLayout"](root)
        form = q["QFormLayout"](); outer.addLayout(form)
        self.csv = q["QLineEdit"](); browse = q["QPushButton"]("选择 CSV")
        browse.clicked.connect(self._choose_csv)
        row = q["QHBoxLayout"](); row.addWidget(self.csv); row.addWidget(browse)
        form.addRow("K线文件", row)
        self.symbol = q["QLineEdit"]("EURUSD"); form.addRow("品种", self.symbol)
        self.timeframe = q["QComboBox"](); self.timeframe.addItems(["M1", "M5", "M15", "M30", "H1", "H4", "D1"]); form.addRow("周期", self.timeframe)
        self.run_button = q["QPushButton"]("运行回测"); self.run_button.clicked.connect(self.run_backtest); form.addRow(self.run_button)
        self.status = q["QLabel"]("请选择包含 time, open, high, low, close, volume 的 CSV")
        outer.addWidget(self.status)
        split = q["QSplitter"](q["Qt"].Orientation.Vertical); outer.addWidget(split, 1)
        self.figure = q["Figure"](figsize=(10, 6)); self.canvas = q["FigureCanvasQTAgg"](self.figure); split.addWidget(self.canvas)
        self.orders = q["QTableWidget"](0, 7); self.orders.setHorizontalHeaderLabels(["订单ID", "方向", "类型", "状态", "手数", "价格", "时间"]); split.addWidget(self.orders)

    def _choose_csv(self):
        path, _ = self._q["QFileDialog"].getOpenFileName(self.window, "选择 K线 CSV", "", "CSV (*.csv)")
        if path: self.csv.setText(path)

    def run_backtest(self):
        path = Path(self.csv.text().strip())
        if not path.exists():
            self._q["QMessageBox"].warning(self.window, "文件不存在", "请先选择有效的 CSV 文件")
            return
        try:
            symbol, timeframe = self.symbol.text().strip(), self.timeframe.currentText()
            self.bars = self.feed.load_bars(symbol, timeframe, path)
            engine = create_engine("backtest", feed=self.feed, strategy=self.strategy_factory(), symbol=symbol, timeframe=timeframe)
            self.result = engine.runtime.run()
            self._draw(symbol)
            self._fill_orders()
            self.status.setText(f"完成：{len(self.bars)} 根K线，{len(self.result.trades)} 笔成交，{len(self.result.orders)} 个订单")
        except Exception as exc:
            self._q["QMessageBox"].critical(self.window, "回测失败", str(exc))

    def _draw(self, symbol: str):
        import matplotlib.dates as mdates
        self.figure.clear(); ax = self.figure.add_subplot(111)
        xs = [b.time for b in self.bars]; width = 0.7 * (mdates.date2num(xs[1]) - mdates.date2num(xs[0])) if len(xs) > 1 else 0.0005
        for b in self.bars:
            x = mdates.date2num(b.time); up = b.close >= b.open; color = "#18a558" if up else "#d64545"
            ax.vlines(x, b.low, b.high, color=color, linewidth=0.8)
            ax.bar(x, abs(b.close-b.open), bottom=min(b.open,b.close), width=width, color=color, alpha=0.85, align="center")
        if self.result:
            buys = [t for t in self.result.trades if t.side == Side.BUY]; sells = [t for t in self.result.trades if t.side == Side.SELL]
            if buys: ax.scatter([t.time for t in buys], [t.price for t in buys], marker="^", color="#00a878", s=55, label="买入")
            if sells: ax.scatter([t.time for t in sells], [t.price for t in sells], marker="v", color="#e63946", s=55, label="卖出")
        ax.set_title(f"{symbol} {self.timeframe.currentText()}  回测订单")
        ax.grid(True, alpha=.25); ax.xaxis_date(); ax.xaxis.set_major_formatter(mdates.DateFormatter("%m-%d %H:%M")); self.figure.autofmt_xdate(); ax.legend(loc="upper left")
        self.canvas.draw()

    def _fill_orders(self):
        table = self.orders; table.setRowCount(0)
        if not self.result: return
        for order in self.result.orders:
            r = table.rowCount(); table.insertRow(r)
            vals = [order.id[:8], order.request.side.value, order.request.order_type.value, order.status.value, str(order.request.volume), "" if order.fill_price is None else str(order.fill_price), order.created_at.isoformat()]
            for c, value in enumerate(vals): table.setItem(r, c, self._q["QTableWidgetItem"](value))
        table.resizeColumnsToContents()

    def show(self):
        self.window.show(); return self.app.exec()


def launch(strategy_factory: Callable[[], object]) -> int:
    return BacktestWindow(strategy_factory).show()
