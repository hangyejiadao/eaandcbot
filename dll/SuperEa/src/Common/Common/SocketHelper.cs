using System;

namespace Common
{
    public static class SocketHelper
    {

        /// <summary>
        /// 判断指定端口号是否被占用
        /// </summary>
        /// <param name="port"></param>
        /// <returns></returns>
        public static bool IsPortOccupedFun2(out Int32 port)
        {
            bool result = false;
            port = 0;
            try
            {
                System.Net.NetworkInformation.IPGlobalProperties iproperties = System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties();
                System.Net.IPEndPoint[] ipEndPoints = iproperties.GetActiveTcpListeners();
                foreach (var item in ipEndPoints)
                {
                    if (item.Port == port)
                    {
                        result = true;
                        int next = port++;
                        IsPortOccupedFun2(out next);
                        port = next;
                        break;
                    }
                }
            }
            catch (Exception)
            {
            }
            return result;
        }
    }
}
