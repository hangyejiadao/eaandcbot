using Common;
using Common.Helper;

using Newtonsoft.Json;

using System;
using System.IO;

namespace SuperEa {
    public static class InteractionHelper {

        public static string RunAutoDialog(string path) {
            try {
                var file = new FileInfo(path);
                var log = new LogHelper(file.Directory.FullName,typeof(GuiController));
                GuiController.setLog(log);
                GuiController.ShowForm(file.Directory.FullName, "SuperEa.dll", nameof(AutoDialog));
                return String.Empty;
            } catch (Exception ex) {
                var error = JsonConvert.SerializeObject(ex);
                return error;
            }
        }

        public static string TestA(string path) {
            try {
                var file = new FileInfo(path);
                var log = new LogHelper(file.Directory.FullName, typeof(GuiController));
                log.Warn("asdfasdf");
                return "";
            } catch (Exception ex) {

                return ex.StackTrace;
            }
           
        }


    }
}
