using log4net;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Helper {
    public class LogHelper {
        private readonly ILog log;
        static LogHelper() {
            var file = new FileInfo(AppDomain.CurrentDomain.BaseDirectory + "/log4net.xml");
            if (file.Exists) {
                log4net.Config.XmlConfigurator.Configure(file);
            }
           
        }
        public LogHelper(Type type) {
            log = LogManager.GetLogger(type);
        }
        public void Warn(string message) {
            log.Warn(message);
        }

        public void Error(string message) {
            log.Error(message);
        }
    }
}
