
using NetMQ;
using NetMQ.Sockets;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Common {

    public static class ZmqHelper {
        static ResponseSocket server;

        public static bool CreateServer(string path) {

            server = new ResponseSocket(path);
            return true;

        }

        public static bool ReceiveFrameString(out string res) {
            bool t = server.TryReceiveFrameString(out res);
            return t;
        }


        public static void SendFrame(string txt) {
            server.SendFrame(txt);
        }


        public static void Dispose(string path) {
            server.Disconnect(path);
            server.Close();
            server.Dispose();
        }


        /// <summary>
        ///Response
        /// </summary>
        /// <param name="path"></param>
        /// <param name="api"></param>
        /// <param name="action"></param>
        /// <returns></returns>
        public static void Response(string path, string api, Action<string> action) {
            Task.Run(() => {
                using (var client = new RequestSocket(path)) {
                    MessageBox.Show(path);
                    client.SendFrame(api);
                    var res = client.ReceiveFrameString();
                    action(res);
                    MessageBox.Show(path);
                }
            }); 
        }





    }

}
