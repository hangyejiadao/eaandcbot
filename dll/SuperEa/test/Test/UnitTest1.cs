using Common.Helper;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MtApi5;
using System;
using System.Collections.Generic;
using System.Linq;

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
            /*
             ad
             
             */
            //var d = Enum.TryParse("1", out ENUM_APPLIED_PRICE t);
            //Console.WriteLine(t);
            //SortedList list = new SortedList();
            //list.Add(1, 1);
            //list.Add(2, 2);
            //list.Add(4, 4);
            //list.Add(9, 9);
            //list.Add(1, "123");
            //list.Add(1, "123");
            //foreach (var item in list) {
            //    Console.WriteLine(item);
            //}


            var datas = new List<int>();
            datas.Add(1);
            datas.Add(2);
            datas.Add(3);
            var datasss = datas.Skip(1);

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
            string res = DateTime.Now.ToString("yyyy.mm.dd [hh:mi]");
            var a = 1;

            double d = 3.0 / 100.0;

            var da = 1;
        }

        public class TestP
        {
            public int Id { get; set; }




        }

        IEnumerable<int> Generate(int n)
        {
            int a = 1; int b = 1;
            yield return a + b;
        }



    }
}
