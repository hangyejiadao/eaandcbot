
using NetMQ;
using NetMQ.Sockets;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common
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

        public static bool ReceiveFrameString(out string res)
        {
            bool t = server.TryReceiveFrameString(out res);
            return t;
        }


        public static void SendFrame(string txt)
        {
            server.SendFrame(txt);
        }


        public static void Dispose(string path)
        {
            server.Disconnect(path);
            server.Close();
            server.Dispose();
        }



    }

}
