import uvicorn
from fastapi import FastAPI
import Mt5.mt5Util as mt5util
import Config.ConfigUtil as configutil

from pydantic import BaseModel
import  Zmq.ZmqUtil as zmqUtil
app = FastAPI()
mt5utilobj= mt5util()

config= configutil("./config.json")

@app.get("/")
def root():
    a = "a"
    b = "b" + a
    return {"hello world": b}
@app.post("/oder")
def realtimeOrder( o:mt5util.Order):
    pass

@app.get("/getallsymbols")
def getallsymbols():
    symbols= mt5utilobj.getAllSymbols()
    return symbols
@app.post("/zmqreq")

def send(content:str):



if __name__ == "__main__":
    obj= mt5util.Mt5util()
    sys=  obj.getsymbols(obj);
    uvicorn.run(app, host="0.0.0.0", port=8000)