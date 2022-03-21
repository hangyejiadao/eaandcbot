using log4net;

using System;
using System.IO;
using System.Windows.Forms;

namespace Common.Helper
{
    public class LogHelper
    {
        private readonly ILog log;

        public LogHelper(string path, Type type)
        {
            var file = new FileInfo(path + "\\log4net.xml");
            MessageBox.Show(file.FullName);
            if (file.Exists)
            {
                log4net.Config.XmlConfigurator.Configure(file); 
            }
            else throw new Exception(file.FullName + "日志配置路径异常");
            log = LogManager.GetLogger(type);
            if (log!=null)
            {
                MessageBox.Show("日志配置成功");
            }
           
        }
        public void Warn(string message)
        {
            if (log!=null)
            {
                log.Warn(message);
            }else MessageBox.Show("日志系统异常");
      
        }

        public void Error(string message)
        {
            if (log != null)
            {
                log.Error(message);
            }
            else MessageBox.Show("日志系统异常");
        }
    }
}
