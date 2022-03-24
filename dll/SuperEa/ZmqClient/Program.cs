using Common;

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
        static   void Main(string[] args)
        {
            //await ZmqHelper.Response("tcp://localhost:" + 5556, StringConsts.ACCOUNTBALANCE(), (res) => {

            //    Console.WriteLine();
            //}); 
            using (var client = new RequestSocket("tcp://localhost:" + 5556)) {
                client.SendFrame("/api/ACCOUNTBALANCE");
                var res =   client.ReceiveFrameString();  
            }
        }
    }
}
