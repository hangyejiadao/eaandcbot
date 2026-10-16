from __future__ import annotations
from datetime import datetime, timezone
from ..enums import OrderStatus, OrderType, Side
from ..models import Order, OrderRequest, OrderResult, Position

class MT5Broker:
    """MetaTrader5 adapter implementing the same Broker contract as backtest."""
    def __init__(self, **initialize_kwargs):
        try:
            import MetaTrader5 as mt5
        except ImportError as exc:
            raise RuntimeError("安装 MetaTrader5 包后才能使用实盘模式") from exc
        self.mt5=mt5
        if not mt5.initialize(**initialize_kwargs): raise RuntimeError(f"MT5 initialize failed: {mt5.last_error()}")
    def shutdown(self): self.mt5.shutdown()
    def positions(self, symbol=None):
        rows=self.mt5.positions_get(symbol=symbol) if symbol else self.mt5.positions_get()
        return [Position(str(x.ticket),x.symbol,Side.BUY if x.type==0 else Side.SELL,float(x.volume),float(x.price_open),datetime.fromtimestamp(x.time,timezone.utc),x.sl,x.tp,float(x.profit)) for x in (rows or [])]
    def orders(self, symbol=None):
        rows=self.mt5.orders_get(symbol=symbol) if symbol else self.mt5.orders_get()
        return [Order(str(x.ticket),OrderRequest(x.symbol,Side.BUY if x.type in (0,2,4) else Side.SELL,OrderType.MARKET,float(x.volume_current),float(x.price_open)),OrderStatus.PENDING,datetime.fromtimestamp(x.time_setup,timezone.utc)) for x in (rows or [])]
    def send_order(self, request):
        info=self.mt5.symbol_info_tick(request.symbol)
        if info is None: return OrderResult(False,message=f"symbol_tick_unavailable:{request.symbol}")
        action=self.mt5.TRADE_ACTION_DEAL if request.order_type==OrderType.MARKET else self.mt5.TRADE_ACTION_PENDING
        typ=self.mt5.ORDER_TYPE_BUY if request.side==Side.BUY else self.mt5.ORDER_TYPE_SELL
        price=info.ask if request.side==Side.BUY else info.bid
        payload={"action":action,"symbol":request.symbol,"volume":request.volume,"type":typ,"price":price,"sl":request.stop_loss or 0.0,"tp":request.take_profit or 0.0,"deviation":20,"magic":request.magic,"comment":request.comment,"type_time":self.mt5.ORDER_TIME_GTC,"type_filling":self.mt5.ORDER_FILLING_IOC}
        result=self.mt5.order_send(payload)
        if result is None: return OrderResult(False,message=str(self.mt5.last_error()))
        accepted=result.retcode in (self.mt5.TRADE_RETCODE_DONE,self.mt5.TRADE_RETCODE_PLACED,self.mt5.TRADE_RETCODE_DONE_PARTIAL)
        order=Order(str(result.order or result.deal),request,OrderStatus.FILLED if result.deal else (OrderStatus.PENDING if accepted else OrderStatus.REJECTED),datetime.now(timezone.utc),request.volume if result.deal else 0.0,price if result.deal else None,str(result.comment))
        return OrderResult(accepted,order,message=str(result.comment))
    def cancel_order(self, order_id): return False
