using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;

namespace Common.Tests
{
    [TestClass()]
    public class SocketHelperTests
    {
        [TestMethod()]
        public void IsPortOccupedFun2Test()
        {
            int a = SocketHelper.IsPortOccupedFun2(5556);
            Console.WriteLine(a);
        }
    }
}