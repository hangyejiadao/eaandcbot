using Newtonsoft.Json;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SuperEa {
    public static class InteractionHelper {
        public static string RunAutoDialog() {
            try {
                Application.EnableVisualStyles(); 
                Application.Run(new AutoDialog());
                return String.Empty;
            } catch (Exception ex) {
                var error = JsonConvert.SerializeObject(ex);
                return error;
            }
        }
    }
}
