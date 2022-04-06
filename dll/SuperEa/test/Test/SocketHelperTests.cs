using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Common.Tests {
    [TestClass()]
    public class SocketHelperTests {
        [TestMethod()]
        public void IsPortOccupedFun2Test() {
            int a = SocketHelper.IsPortOccupedFun2(5556);
            Console.WriteLine(a);
        }
    }
}