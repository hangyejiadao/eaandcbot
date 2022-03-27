using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;

namespace Common
{
    public static class SocketHelper
    {

        /// <summary>
        /// 判断指定端口号是否被占用
        /// </summary>
        /// <param name="port"></param>
        /// <returns></returns>
        public static int IsPortOccupedFun2(Int32 port)
        {
            try
            {
                IPGlobalProperties iproperties = IPGlobalProperties.GetIPGlobalProperties();
                IList<IPEndPoint> ipEndPoints = iproperties.GetActiveTcpListeners().ToList();
                var ports = ipEndPoints.Select(d => d.Port).ToList();
                var res = IsExists(ports, port);
                return res;
            }
            catch (Exception)
            {
                return 0;
            }
        }
         
        public static int IsExists(IList<int> ports, int port)
        {
            if (ports.Any(t => t == port))
                return IsExists(ports, ++port);
            else return port;
        }

    }
}
