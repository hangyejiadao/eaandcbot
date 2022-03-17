using Common;
using Common.Helper;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
using System.IO;

namespace Test {
    [TestClass]
    public class UnitTest1 {
        [TestMethod]
        public void TestMethod1() {
            var fi = new FileInfo(@"D:\MetaTrader 5\MQL5\Experts\mql5\SuperEa\UI.mqh");
            var na = fi.DirectoryName;
            var log = new LogHelper(na, typeof(UnitTest1));
            Console.WriteLine();
        }
    }
}
