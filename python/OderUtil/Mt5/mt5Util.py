import MetaTrader5 as mt5
from pydantic import BaseModel

class Order(BaseModel):
    symbol:str
    lot :float
    magic_number:int
    comment :str
    def __init__(self, symbol, lot, magic_number, comment):
        self.symbol = symbol
        self.lot = lot
        self.magic_number = magic_number
        self.comment = comment


class   Mt5util:


    def __init__(self):
        if(mt5.initialize()==False):
            print("initialize() failed")  

    def connect(self):
        if not mt5.initialize():
            print("initialize() failed")
            mt5.shutdown()
            return False
        return True
    def get_version(self):
         return mt5.version()
    def disconnect(self):
        mt5.shutdown()

    def get_symbol_info(self):
        symbol_info = mt5.symbol_info(self.symbol)
        if symbol_info is None:
            print(f"Symbol {self.symbol} not found")
            return None
        return symbol_info
    def executeorder(self,o:Order):
      if(  mt5.symbol_select(o.symbol)):
          print("存在symbols")

    def get_balance(self):
        account_info = mt5.account_info()
        if account_info is None:
            print("Failed to get account info")
            return None
        return account_info.balance
    def get_profit(self):   
        account_info = mt5.account_info()
        if account_info is None:
            print("Failed to get account info")
            return None
        return account_info.profit
    def get_equity(self):   
        account_info = mt5.account_info()
        if account_info is None:
            print("Failed to get account info")
            return None
        return account_info.equity
    def get_margin(self):
        account_info = mt5.account_info()
        if account_info is None:
            print("Failed to get account info")
            return None
        return account_info.margin_free     