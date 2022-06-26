using System.IO;
using System.Linq;

using Common;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace SuperEa.Tests {
    [TestClass()]
    public class InteractionHelperTests {
        [TestMethod()]
        public void RunAutoDialogTest() {

            string path = @"D:\Program Files\MetaTrader 5\MQL5\Libraries";

            var files = Directory.GetFiles(path).ToList().Where(d => d.EndsWith("dll")).Select(x => new FileInfo(x).Name).Select(x => "#import  \"" + x + "\"");
            var data = string.Join("\r\n", files);
            System.Console.WriteLine(data);
        }


        [TestMethod()]
        public void TestA() {

            var res = StringConsts.getData("asdfasdf?123");


            System.Console.WriteLine(res);

        }
    }







}