import zmq
context = zmq.Context()
socket = context.socket(zmq.REQ)
while True:        
    socket.connect('tcp://localhost:8887')
    socket.send_string('request')

    message = socket.recv()
    print(message)