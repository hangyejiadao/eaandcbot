import  zmq
from pydantic_core.core_schema import UrlSchema
from zmq import Context

context = zmq.Context()
socket = context.socket(zmq.REQ)

class ZmqUtil:
    Url:str
    def __init__(self,mUrl:str):
        Url=mUrl
        socket.connect(Url)

    def Request(self,content:str):
        socket.send_string(content)
        # 接收回复
        reply=socket.recv_string()
        print(f"服务端回复:{reply}")
