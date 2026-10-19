from __future__ import annotations
import importlib.util, inspect, queue, sys, threading
from pathlib import Path
from typing import Callable

try:
    from .data.csv import CsvDataFeed
    from .factory import create_engine
    from .strategy import Strategy
except ImportError:
    sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
    from mt5_engine.data.csv import CsvDataFeed
    from mt5_engine.factory import create_engine
    from mt5_engine.strategy import Strategy

def run_qt(strategy_factory: Callable[[], object] | None = None) -> int:
    from PySide6.QtCore import QTimer
    from PySide6.QtWidgets import QApplication, QFileDialog, QFormLayout, QHBoxLayout, QLabel, QLineEdit, QMainWindow, QMessageBox, QPushButton, QTabWidget, QTableWidget, QTableWidgetItem, QVBoxLayout, QWidget, QComboBox
    from matplotlib.backends.backend_qtagg import FigureCanvasQTAgg
    from matplotlib.figure import Figure

    class Window(QMainWindow):
        def __init__(self):
            super().__init__(); self.setWindowTitle("MT5 Python Qt Engine"); self.resize(1400, 900)
            self.feed = CsvDataFeed("."); self.factories = {}
            if strategy_factory: self.factories[getattr(strategy_factory, "__name__", "DefaultStrategy")] = strategy_factory
            self.results = queue.Queue(); self.poller = QTimer(self); self.poller.timeout.connect(self.poll_result); self.poller.start(100)
            self.live_engine = None; self.live_timer = QTimer(self); self.live_timer.timeout.connect(self.refresh_live)
            tabs = QTabWidget(); self.setCentralWidget(tabs); tabs.addTab(self.backtest_tab(), "回测"); tabs.addTab(self.live_tab(), "实盘")

        def strategy_controls(self, form):
            self.strategy_box = QComboBox(); self.strategy_box.addItems(list(self.factories) or ["未选择策略"]); b = QPushButton("加载策略"); b.clicked.connect(self.load_strategy); row = QHBoxLayout(); row.addWidget(self.strategy_box); row.addWidget(b); form.addRow("策略", row)

        def backtest_tab(self):
            w = QWidget(); box = QVBoxLayout(w); form = QFormLayout(); box.addLayout(form); self.strategy_controls(form)
            self.source = QComboBox(); self.source.addItems(["CSV 文件", "MT5 历史数据"]); form.addRow("数据源", self.source)
            self.csv = QLineEdit(); b = QPushButton("选择 CSV"); b.clicked.connect(self.choose_csv); row = QHBoxLayout(); row.addWidget(self.csv); row.addWidget(b); form.addRow("K线文件", row)
            self.symbol = QLineEdit("EURUSD"); form.addRow("品种", self.symbol); self.tf = QComboBox(); self.tf.addItems(["M1","M2","M3","M4","M5","M6","M10","M12","M15","M20","M30","H1","H2","H3","H4","H6","H8","H12","D1","W1","MN1"]); form.addRow("周期", self.tf)
            self.count = QLineEdit("5000"); form.addRow("K线数量", self.count); self.run_button = QPushButton("运行回测"); self.run_button.clicked.connect(self.run_backtest); form.addRow(self.run_button); self.status = QLabel("等待运行"); box.addWidget(self.status)
            self.figure = Figure(figsize=(10, 6)); self.canvas = FigureCanvasQTAgg(self.figure); box.addWidget(self.canvas, 1)
            self.orders = QTableWidget(0, 6); self.orders.setHorizontalHeaderLabels(["ID","方向","类型","状态","手数","成交价"]); box.addWidget(self.orders)
            self.history = QTableWidget(0, 6); self.history.setHorizontalHeaderLabels(["成交时间","方向","手数","价格","盈亏","订单ID"]); box.addWidget(self.history); return w

        def live_tab(self):
            w = QWidget(); box = QVBoxLayout(w); form = QFormLayout(); box.addLayout(form); self.live_strategy = QComboBox(); self.live_strategy.addItems(list(self.factories) or ["未选择策略"]); form.addRow("策略", self.live_strategy); self.live_symbol = QLineEdit("EURUSD"); form.addRow("品种", self.live_symbol); a = QPushButton("连接 MT5 并启动实盘"); a.clicked.connect(self.start_live); b = QPushButton("停止实盘"); b.clicked.connect(self.stop_live); row = QHBoxLayout(); row.addWidget(a); row.addWidget(b); form.addRow(row); self.live_status = QLabel("未连接"); box.addWidget(self.live_status); self.positions = QTableWidget(0, 5); self.positions.setHorizontalHeaderLabels(["票号","品种","方向","手数","开仓价"]); box.addWidget(self.positions, 1); return w

        def choose_csv(self):
            p, _ = QFileDialog.getOpenFileName(self, "选择 K线 CSV", "", "CSV (*.csv)");
            if p: self.csv.setText(p)

        def load_strategy(self):
            p, _ = QFileDialog.getOpenFileName(self, "选择策略", "", "Python (*.py)");
            if not p: return
            try:
                spec = importlib.util.spec_from_file_location("user_strategy", p); mod = importlib.util.module_from_spec(spec); spec.loader.exec_module(mod); found = {n:c for n,c in inspect.getmembers(mod, inspect.isclass) if issubclass(c, Strategy) and c is not Strategy}
                if not found: raise ValueError("文件中没有 Strategy 子类")
                self.factories.update(found)
                for c in (self.strategy_box, self.live_strategy): c.clear(); c.addItems(list(self.factories)); c.setCurrentText(next(iter(found)))
            except Exception as exc: QMessageBox.critical(self, "策略加载失败", str(exc))

        def run_backtest(self):
            try:
                symbol, tf = self.symbol.text().strip(), self.tf.currentText()
                if self.source.currentIndex() == 0:
                    path = Path(self.csv.text().strip())
                    if not path.is_file(): QMessageBox.warning(self, "提示", "请先选择有效 CSV 文件"); return
                    bars = self.feed.load_bars(symbol, tf, path)
                else:
                    bars = self.feed.load_mt5_bars(symbol, tf, int(self.count.text() or 5000)); symbol = bars[0].symbol if bars else symbol
                factory = self.factories.get(self.strategy_box.currentText())
                if not factory: raise ValueError("请先选择策略")
                self.run_button.setEnabled(False); self.status.setText("后台回测中，界面仍可操作…")
                threading.Thread(target=self.worker, args=(symbol, tf, bars, factory), daemon=True).start()
            except Exception as exc: QMessageBox.critical(self, "回测失败", str(exc))

        def worker(self, symbol, tf, bars, factory):
            try:
                engine = create_engine("backtest", feed=self.feed, strategy=factory(), symbol=symbol, timeframe=tf); self.results.put((True, bars, engine.runtime.run()))
            except Exception as exc: self.results.put((False, exc))

        def poll_result(self):
            try: item = self.results.get_nowait()
            except queue.Empty: return
            self.run_button.setEnabled(True)
            if not item[0]: self.status.setText("回测失败"); QMessageBox.critical(self, "回测失败", str(item[1])); return
            _, bars, result = item; self.show_result_window(bars, result)
            for o in result.orders:
                r=self.orders.rowCount(); self.orders.insertRow(r); vals=[o.id[:8],o.request.side.value,o.request.order_type.value,o.status.value,str(o.request.volume),"" if o.fill_price is None else str(o.fill_price)]
                for c,v in enumerate(vals): self.orders.setItem(r,c,QTableWidgetItem(v))
            for t in result.trades:
                r=self.history.rowCount(); self.history.insertRow(r); vals=[t.time.isoformat(),t.side.value,str(t.volume),str(t.price),f"{t.pnl:.2f}",t.order_id[:8]]
                for c,v in enumerate(vals): self.history.setItem(r,c,QTableWidgetItem(v))
            self.status.setText(f"完成：{len(bars)} 根K线，{len(result.trades)} 笔成交")

        def show_result_window(self, bars, result):
            from matplotlib.figure import Figure
            from matplotlib.backends.backend_qtagg import FigureCanvasQTAgg
            window = QMainWindow(self); window.setWindowTitle("回测结果 - K线与订单"); window.resize(1300, 850)
            root = QWidget(); layout = QVBoxLayout(root); window.setCentralWidget(root)
            fig = Figure(figsize=(10, 6)); canvas = FigureCanvasQTAgg(fig); layout.addWidget(canvas, 1)
            orders = QTableWidget(0, 6); orders.setHorizontalHeaderLabels(["ID","方向","类型","状态","手数","成交价"]); layout.addWidget(orders)
            history = QTableWidget(0, 6); history.setHorizontalHeaderLabels(["成交时间","方向","手数","价格","盈亏","订单ID"]); layout.addWidget(history)
            self.draw_to(fig, canvas, bars, result)
            for o in result.orders:
                r=orders.rowCount(); orders.insertRow(r); vals=[o.id[:8],o.request.side.value,o.request.order_type.value,o.status.value,str(o.request.volume),"" if o.fill_price is None else str(o.fill_price)]
                for c,v in enumerate(vals): orders.setItem(r,c,QTableWidgetItem(v))
            for t in result.trades:
                r=history.rowCount(); history.insertRow(r); vals=[t.time.isoformat(),t.side.value,str(t.volume),str(t.price),f"{t.pnl:.2f}",t.order_id[:8]]
                for c,v in enumerate(vals): history.setItem(r,c,QTableWidgetItem(v))
            self.result_window = window; window.show(); window.raise_(); window.activateWindow()

        def draw(self, bars, result):
            import matplotlib.dates as mdates
            try: from .enums import Side
            except ImportError: from mt5_engine.enums import Side
            self.figure.clear(); ax=self.figure.add_subplot(111); xs=[b.time for b in bars]; width=.0005 if len(xs)<2 else .7*(mdates.date2num(xs[1])-mdates.date2num(xs[0]))
            for b in bars:
                x=mdates.date2num(b.time); color="#18a558" if b.close>=b.open else "#d64545"; ax.vlines(x,b.low,b.high,color=color); ax.bar(x,abs(b.close-b.open),bottom=min(b.open,b.close),width=width,color=color)
            for side,marker,color,label in [(Side.BUY,"^","#00a878","买入"),(Side.SELL,"v","#e63946","卖出")]:
                ts=[t for t in result.trades if t.side==side]
                if ts: ax.scatter([t.time for t in ts],[t.price for t in ts],marker=marker,color=color,label=label)
            ax.xaxis_date(); ax.grid(alpha=.25); ax.legend(); self.canvas.draw()

        def draw_to(self, figure, canvas, bars, result):
            old_figure, old_canvas = self.figure, self.canvas
            self.figure, self.canvas = figure, canvas
            self.draw(bars, result)
            self.figure, self.canvas = old_figure, old_canvas

        def start_live(self):
            try: self.live_engine=create_engine("live"); self.live_timer.start(1000); self.live_status.setText("已连接 MT5")
            except Exception as exc: QMessageBox.critical(self, "连接失败", str(exc))
        def stop_live(self):
            self.live_timer.stop(); self.live_engine=None; self.live_status.setText("已停止")
        def refresh_live(self):
            if self.live_engine:
                rows=self.live_engine.broker.positions(self.live_symbol.text().strip()); self.positions.setRowCount(0)
                for p in rows:
                    r=self.positions.rowCount(); self.positions.insertRow(r)
                    for c,v in enumerate([p.id,p.symbol,p.side.value,str(p.volume),str(p.entry_price)]): self.positions.setItem(r,c,QTableWidgetItem(v))

    app=QApplication.instance() or QApplication(sys.argv); win=Window(); win.show(); return app.exec()

if __name__ == "__main__":
    from strategies.simple_sma import SimpleSmaStrategy
    raise SystemExit(run_qt(SimpleSmaStrategy))
