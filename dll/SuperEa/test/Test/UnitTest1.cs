using Common;
using Common.Helper;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;

namespace Test {
    [TestClass]
    public class UnitTest1 {
        [TestMethod]
        public void TestMethod1() {

            LogHelper log = new LogHelper(typeof(UnitTest1));
            log.Warn("adfasdfa");
        }
    }
}
