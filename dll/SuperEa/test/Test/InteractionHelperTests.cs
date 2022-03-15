using Microsoft.VisualStudio.TestTools.UnitTesting;

using SuperEa;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace SuperEa.Tests {
    [TestClass()]
    public class InteractionHelperTests {
        [TestMethod()]
        public void RunAutoDialogTest() {
           // var error = InteractionHelper.RunAutoDialog();
            DirectoryInfo d = new DirectoryInfo("./");
            var data = d.GetFiles();

        }
    }
}