using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

using log4net;

namespace Common.Helper {
    public class LogHelper {
        private readonly ILog log;

        public LogHelper(Type type) {
            var file= Resource.log4net;
            byte[] array = Encoding.ASCII.GetBytes(file);
            MemoryStream stream = new MemoryStream(array);             //convert stream 2 string      
             
            log4net.Config.XmlConfigurator.Configure(stream); 
            log = LogManager.GetLogger(type);


        }
        public void Warn(string message) {
            //if (log != null) {
            //   // log.Warn(message);
            //} else MessageBox.Show("日志系统异常");

        }

        public void Error(string message) {
            //if (log != null) {
            //   // log.Error(message);
            //} else MessageBox.Show("日志系统异常");
        }
    }
}
