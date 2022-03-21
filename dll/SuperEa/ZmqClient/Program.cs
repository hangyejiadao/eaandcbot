using NetMQ;
using NetMQ.Sockets;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ZmqClient
{
    internal class Program
    {
        static void Main(string[] args)
        {
            using (var client = new RequestSocket(">tcp://localhost:5556"))  // connect
            {
                int i = 0;
                while (true)
                {// Send a message from the client socket
                    client.SendFrame((i++).ToString());
                    // Receive the message from the server socket 
                    // Receive the response from the client socket
                    string m2 = client.ReceiveFrameString();
                    Console.WriteLine("From Server: {0}", m2);

                }

            }
        }
    }
}
