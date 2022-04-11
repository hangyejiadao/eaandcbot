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

            /*
             123123123123123
             */
            int a = SocketHelper.IsPortOccupedFun2(5556);
            Console.WriteLine(a);
        }
    }
}