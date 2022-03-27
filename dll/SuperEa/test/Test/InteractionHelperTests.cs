using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.IO;
using System.Linq;

namespace SuperEa.Tests
{
    [TestClass()]
    public class InteractionHelperTests
    {
        [TestMethod()]
        public void RunAutoDialogTest()
        {

            string path = @"D:\Program Files\MetaTrader 5\MQL5\Experts\mql5\SuperEa\lib";

            var files = Directory.GetFiles(path).ToList().Where(d => d.EndsWith("dll")).Select(x => new FileInfo(x).Name).Select(x => "#import  \"./lib/" + x + "\"");
            var data = string.Join("\r\n", files);
            System.Console.WriteLine(data);
        }
    }
}