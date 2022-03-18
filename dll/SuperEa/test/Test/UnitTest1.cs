using System;

using Common.Helper;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MtApi5;

namespace Test {
    [TestClass]
    public class UnitTest1 {
        [TestMethod]
        public void TestMethod1() {
            var data = EnumHelper.ConverEnumToKeyValue(typeof(ENUM_APPLIED_PRICE));
            var dics = EnumHelper.ConverEnumToDic(typeof(ENUM_APPLIED_PRICE));
            System.Console.WriteLine();
            int tm = 1;
            var d = Enum.TryParse("1", out ENUM_APPLIED_PRICE t);
            Console.WriteLine(t);

        }
    }
}
