using NetMQ;
using NetMQ.Sockets;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ZmqServer
{
    internal class Program
    {
        static void Main(string[] args)
        {
            using (var server = new ResponseSocket("@tcp://localhost:5556"))
            {
                while (true)
                {
                    // Receive the message from the server socket
                    bool t = server.TryReceiveFrameString(out string res);
                    if (t)
                    {
                        Console.WriteLine("From Client: {0}", res);
                        // Send a response back from the server
                        server.SendFrame("Hi Back");

                    }
                }
             
            }
        }
    }
}
