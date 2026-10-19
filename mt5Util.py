import MetaTrader5 as mt5
from MetaTrader5 import OrderSendResult, SymbolInfo


class Mt5util:
    symbol: str
    lot: float
    magic_number: int
    comment: str

    def connect(self) -> bool:
        if not mt5.initialize():
            print("initialize() failed")
            mt5.shutdown()
            return False
        return True

    def disconnect(self) -> None:
        mt5.shutdown()

    def get_symbol_info(self) -> SymbolInfo | None:
        symbol_info = mt5.symbol_info(self.symbol)
        if symbol_info is None:
            print(f"Symbol {self.symbol} not found")
            return None
        return symbol_info

    def buy(self) -> OrderSendResult | None:
        tick = mt5.symbol_info_tick(self.symbol)
        if tick is None:
            print(f"Symbol {self.symbol} tick not found")
            return None

        order = mt5.ORDER_TYPE_BUY
        price = tick.ask
        slippage = 10
        request = {
            "action": mt5.TRADE_ACTION_DEAL,
            "symbol": self.symbol,
            "volume": self.lot,
            "type": order,
            "price": price,
            "slippage": slippage,
            "magic": self.magic_number,
            "comment": self.comment,
            "type_time": mt5.ORDER_TIME_GTC,
            "type_filling": mt5.ORDER_FILLING_IOC,
        }
        return mt5.order_send(request)
