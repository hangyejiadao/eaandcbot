from pickle import TRUE
import zmq

context = zmq.Context()
socket = context.socket(zmq.REP) # 设置socket的类型
socket.bind('tcp://*:8887') # 端口绑定


while TRUE:
    message = socket. 
      recv() # 收到的是byte类型
    