using System;
using System.Collections;

using Common.Helper;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MtApi5;

namespace Test
{
    [TestClass]
    public class UnitTest1
    {

        [TestMethod]
        public void TestMethod1()
        {
            var data = EnumHelper.ConverEnumToKeyValue(typeof(ENUM_APPLIED_PRICE));
            var dics = EnumHelper.ConverEnumToDic(typeof(ENUM_APPLIED_PRICE));
            System.Console.WriteLine();
            int tm = 1;
            var d = Enum.TryParse("1", out ENUM_APPLIED_PRICE t);
            Console.WriteLine(t);
            SortedList list = new SortedList();
            list.Add(1, 1);
            list.Add(2, 2);
            list.Add(4, 4);
            list.Add(9, 9);
            list.Add(1, "123");
            list.Add(1, "123");
            foreach (var item in list)
            {
                Console.WriteLine(item);
            }
        }


        [TestMethod]
        public void Test2()
        {
            var a = "1a";
            var res = a.StringToInt();
            Assert.AreEqual(res, 1);
        }




        [TestMethod]
        public void Test3()
        {
            //TestP[] arr = new TestP[2] { new TestP(), new TestP() };
            //arr[0] = new TestP() { Id = 1 };
            //var test=arr[0];
            //test.Id = 2;
            //Console.WriteLine(arr[1].Id);
            //Console.WriteLine();
           
        }

        public class TestP
        {
            public int Id { get; set; }
        }


        
         

    }
}
