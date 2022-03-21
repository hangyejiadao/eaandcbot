using NetMQ;
using NetMQ.Sockets;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Helper
{

    public static class ZmqHelper
    {
        static ResponseSocket server;

        public static bool CreateServer(string path)
        {
            try
            {
                server = new ResponseSocket(path);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static string ReceiveFrameString()
        {
            return server.ReceiveFrameString();
        }


        public static void SendFrame(string txt)
        {
            server.SendFrame(txt);
        }


        public static void Dispose(string path)
        {
            server.Disconnect(path);
            server.Dispose();
        }



    }

}
