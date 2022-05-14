using Common;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.IO;
using System.Linq;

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
            var res = WebHelper.QiyeWx("adf", @"https://qyapi.weixin.qq.com/cgi-bin/webhook/send?key=97858adb-bb8a-4db0-9c90-7104f41e279f");
                     
        }
    }







}