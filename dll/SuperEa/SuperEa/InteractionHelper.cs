using Common;

using Newtonsoft.Json;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SuperEa {
    public static class InteractionHelper {

        public static string RunAutoDialog(string path) {
            try {
                var file = new FileInfo(path);
                GuiController.ShowForm(file.Directory.FullName, "SuperEa.dll", nameof(AutoDialog));
                return String.Empty;
            } catch (Exception ex) {
                var error = JsonConvert.SerializeObject(ex);
                return error;
            }
        }

        public static string TestA() {
            string dr = AppDomain.CurrentDomain.BaseDirectory;
            string e = Environment.CurrentDirectory;
            return e;
        }


    }
}
