from __future__ import annotations
from dataclasses import dataclass, field
from datetime import datetime
from uuid import uuid4
from ..enums import OrderStatus, OrderType, PositionMode, Side
from ..models import *

@dataclass
class BacktestConfig:
    initial_balance: float = 10000.0
    position_mode: PositionMode = PositionMode.NETTING
    default_spec: SymbolSpec = field(default_factory=lambda: SymbolSpec(symbol="DEFAULT"))
    slippage_points: float = 0.0
    use_next_bar_open: bool = True

class BacktestAccount:
    def __init__(self, config: BacktestConfig): self.balance=config.initial_balance; self._equity=self.balance; self._margin=0.0; self._unrealized=0.0; self._time=datetime.min
    def update(self, now, equity, unrealized): self._time=now; self._equity=equity; self._unrealized=unrealized
    def snapshot(self): return AccountSnapshot(self._time,self.balance,self._equity,self._margin,max(0.0,self._equity-self._margin),self.balance, self._unrealized)

class BacktestBroker:
    def __init__(self, config: BacktestConfig):
        self.config=config; self.account=BacktestAccount(config); self._orders={}; self._trades=[]; self._positions={}; self._specs={}; self._last={}; self._pending=[]; self._realized=0.0
    def set_symbol_spec(self, spec): self._specs[spec.symbol]=spec
    def _spec(self, symbol): return self._specs.get(symbol, SymbolSpec(symbol=symbol))
    def orders(self, symbol=None): return [o for o in self._orders.values() if symbol is None or o.request.symbol==symbol]
    def positions(self, symbol=None): return [p for p in self._positions.values() if symbol is None or p.symbol==symbol and p.volume>0]
    def send_order(self, request):
        spec=self._spec(request.symbol); reason=self._validate(request,spec)
        order=Order(str(uuid4()),request,OrderStatus.REJECTED if reason else OrderStatus.PENDING,self.account._time,reason=reason)
        self._orders[order.id]=order
        if reason: return OrderResult(False,order,message=reason)
        if request.order_type==OrderType.MARKET and request.symbol in self._last:
            return self._fill(order,self._execution_price(request,self._last[request.symbol]))
        self._pending.append(order); return OrderResult(True,order,message="accepted")
    def _validate(self,r,s):
        if r.volume < s.volume_min or r.volume > s.volume_max: return "volume_out_of_range"
        steps=round((r.volume-s.volume_min)/s.volume_step)
        if abs((s.volume_min+steps*s.volume_step)-r.volume)>1e-9: return "invalid_volume_step"
        if r.order_type!=OrderType.MARKET and r.price is None: return "price_required"
        return ""
    def _execution_price(self,r,tick):
        p=tick.ask if r.side==Side.BUY else tick.bid; slip=self.config.slippage_points*self._spec(r.symbol).point
        return p + slip if r.side==Side.BUY else p-slip
    def _fill(self,order,price):
        r=order.request; spec=self._spec(r.symbol); commission=spec.commission_per_lot*r.volume
        tr=Trade(str(uuid4()),order.id,r.symbol,r.side,r.volume,price,self.account._time,commission=commission,slippage=self.config.slippage_points*spec.point)
        order.status=OrderStatus.FILLED; order.filled_volume=r.volume; order.fill_price=price; self._trades.append(tr); self._apply_trade(tr,r); return OrderResult(True,order,tr,"filled")
    def _apply_trade(self,tr,r):
        same=[p for p in self._positions.values() if p.symbol==tr.symbol and p.side==tr.side]
        opposite=[p for p in self._positions.values() if p.symbol==tr.symbol and p.side!=tr.side]
        if self.config.position_mode==PositionMode.HEDGING or not opposite:
            p=Position(str(uuid4()),tr.symbol,tr.side,tr.volume,tr.price,tr.time,r.stop_loss,r.take_profit); self._positions[p.id]=p; return
        p=opposite[0]; closed=min(p.volume,tr.volume); direction=1 if p.side==Side.BUY else -1; pnl=(tr.price-p.entry_price)*direction*closed* self._spec(tr.symbol).contract_size
        tr.pnl = pnl-tr.commission
        p.volume-=closed; p.realized_pnl+=pnl; self._realized+=tr.pnl; self.account.balance+=tr.pnl
        remain=tr.volume-closed
        if p.volume<=1e-12: del self._positions[p.id]
        if remain>1e-12: self._positions[str(uuid4())]=Position(str(uuid4()),tr.symbol,tr.side,remain,tr.price,tr.time,r.stop_loss,r.take_profit)
    def cancel_order(self, order_id):
        o=self._orders.get(order_id)
        if not o or o.status!=OrderStatus.PENDING: return False
        o.status=OrderStatus.CANCELED; self._pending=[x for x in self._pending if x.id!=order_id]; return True
    def on_tick(self,tick):
        self._last[tick.symbol]=tick; self.account._time=tick.time
        for o in list(self._pending):
            if o.request.expiration and tick.time>=o.request.expiration: self.cancel_order(o.id); continue
            r=o.request; trigger=(r.order_type==OrderType.LIMIT and ((r.side==Side.BUY and tick.ask<=r.price) or (r.side==Side.SELL and tick.bid>=r.price))) or (r.order_type==OrderType.STOP and ((r.side==Side.BUY and tick.ask>=r.price) or (r.side==Side.SELL and tick.bid<=r.price)))
            if trigger: self._pending.remove(o); self._fill(o,self._execution_price(r,tick))
        self._mark_to_market(tick)
    def _mark_to_market(self,tick):
        unreal=0.0
        for p in self.positions(tick.symbol):
            exitp=tick.bid if p.side==Side.BUY else tick.ask; direction=1 if p.side==Side.BUY else -1; unreal+=(exitp-p.entry_price)*direction*p.volume*self._spec(p.symbol).contract_size
        self.account.update(tick.time,self.account.balance+unreal,unreal)

class BacktestRuntime:
    def __init__(self, feed, broker, strategy, symbol, timeframe): self.feed=feed; self.broker=broker; self.strategy=strategy; self.symbol=symbol; self.timeframe=timeframe; self.history=[]
    def run(self, start=None, end=None):
        from ..strategy import StrategyContext
        bars=list(self.feed.iter_bars(self.symbol,self.timeframe,start,end)); ctx=StrategyContext("backtest",self.feed,self.broker,self.broker.account, type("Clock",(),{"now":None})(), {}, {})
        self.strategy.on_start(ctx)
        equity_curve = []
        for i,b in enumerate(bars):
            ctx.clock.now=b.time; self.broker.account._time=b.time; self.history.append(b)
            prev=bars[i-1] if i else None
            if prev:
                tick=type("T",(),{"time":b.time,"symbol":b.symbol,"bid":b.open,"ask":b.open+(b.spread or 0),"last":b.open,"volume":b.volume})()
                self.broker.on_tick(tick)
            self.strategy.on_bar(b)
            self.broker._mark_to_market(type("T",(),{"time":b.time,"symbol":b.symbol,"bid":b.close,"ask":b.close+(b.spread or 0)})())
            equity_curve.append(self.broker.account.snapshot())
        self.strategy.on_stop(); return BacktestResult(self.broker.orders(),self.broker._trades,self.broker.positions(),equity_curve,{})
