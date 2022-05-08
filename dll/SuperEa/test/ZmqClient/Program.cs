
using NetMQ;
using NetMQ.Sockets;

namespace ZmqClient
{
    internal class Program
    {
        static void Main(string[] args)
        {
            //await ZmqHelper.Response("tcp://localhost:" + 5556, StringConsts.ACCOUNTBALANCE(), (res) => {

            //    Console.WriteLine();
            //}); 
            using (var client = new RequestSocket("tcp://localhost:" + 5556))
            {
                client.SendFrame("/api/ACCOUNTBALANCE");
                var res = client.ReceiveFrameString();
            }
        }
    }
}
