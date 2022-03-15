using Common;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;

namespace Test {
    [TestClass]
    public class UnitTest1 {
        [TestMethod]
        public void TestMethod1() {

            DateTime d = DateTime.Now;
            GuiController.ShowForm("SuperEa.dll", "AutoDialog");
        }
    }
}
