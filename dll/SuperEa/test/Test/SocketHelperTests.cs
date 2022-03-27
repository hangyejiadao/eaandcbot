using Microsoft.VisualStudio.TestTools.UnitTesting;
using Common;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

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