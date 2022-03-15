using Common;

using Newtonsoft.Json;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SuperEa {
    public static class InteractionHelper {
        public static string RunAutoDialog() {
            try {
                Thread thread = new Thread(() => Application.Run(new AutoDialog()));
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                Thread.Sleep(200);
                return String.Empty;
            } catch (Exception ex) {
                var error = JsonConvert.SerializeObject(ex);
                return error;
            }
        }
    }
}
