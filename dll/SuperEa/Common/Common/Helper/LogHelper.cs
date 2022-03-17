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

        public LogHelper(string path, Type type) {
            var file = new FileInfo(path + "\\log4net.xml");
            if (file.Exists) {
                log4net.Config.XmlConfigurator.Configure(file);
            } else throw new Exception(file.FullName + "日志配置路径异常");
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
