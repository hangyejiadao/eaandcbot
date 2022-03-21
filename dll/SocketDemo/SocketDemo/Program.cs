using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using ZeroMQ;

namespace SocketDemo
{
    internal class Program
    {
        static void Main(string[] args)
        {
            using (var requester = new ZSocket(ZSocketType.REQ))
            {
                // Connect
                requester.Connect("tcp://127.0.0.1:5555",out ZError error);
                for (int n = 0; n < 10000; ++n)
                {
                    string requestText = n.ToString();
                    Console.Write("Sending {0}...", n);
                    // Send
                    requester.Send(new ZFrame(requestText));
                    // Receive
                    using (ZFrame reply = requester.ReceiveFrame())
                    {
                        Console.WriteLine(" Received: {0}   ", reply.ReadString());
                    }
                }
            }
        }
    }
}
