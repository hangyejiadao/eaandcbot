import uvicorn
from fastapi import FastAPI
import Mt5.mt5Util as mt5util
from pydantic import BaseModel
 

 
app = FastAPI()
mt5utilobj= mt5util()


@app.get("/")
def root():
    a = "a"
    b = "b" + a
    return {"hello world": b}
@app.post("/oder")
def realtimeOrder( o:mt5util.Order):
    mt5utilobj.

@app.get("/getallsymbols")
def getallsymbols():
    symbols= mt5utilobj.getAllSymbols()
    return symbols


if __name__ == "__main__":
    obj= mt5util.Mt5util()
    sys=  obj.getsymbols(obj);
    uvicorn.run(app, host="0.0.0.0", port=8000)