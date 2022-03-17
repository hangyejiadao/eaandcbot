using Common;
using Common.Helper;

using Newtonsoft.Json;

using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace SuperEa {
    public static class InteractionHelper {

        public static string RunAutoDialog(string path) {
            try {
                var file = new FileInfo(path);
                var log = new LogHelper(file.DirectoryName, typeof(GuiController));
                GuiController.setLog(log);
                var data = file.DirectoryName + "\\SuperEa.exe";
                GuiController.ShowForm(data, nameof(AutoDialog)); 
                return String.Empty;
            } catch (Exception ex) {
                var error = JsonConvert.SerializeObject(ex);
                return error;
            }
        }

        public static string TestA(string path) {
            try {
                var file = new FileInfo(path);
                var log = new LogHelper(path, typeof(GuiController));
                log.Warn("asdfasdf");
                return "";
            } catch (Exception ex) {
                return ex.StackTrace;
            }
        }


    }
}
