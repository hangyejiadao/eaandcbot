using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace TestApp
{
    [TestClass]
    public class UnitTest1
    {
        [TestMethod]
        public void TestMethod1()
        {
            var dats = new List<A>() {
              new A(1),
              new A(2),

              new A(3),
              new A(4),
              new A(5),
              new A(6),


          };
            var dd = dats.FirstOrDefault(x => x.a == 1);
            dd.a = 3333;

        }


    }


    public class A
    {
        public A(int aa)
        {
            a = aa;
        }
        public int a { get; set; }


    }
}
