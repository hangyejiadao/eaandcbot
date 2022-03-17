
using Common;

using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace Test {
    [TestClass]
    public class UnitTest1 {
        [TestMethod]
        public void TestMethod1() {
            string path = "D:\\Program Files\\MetaTrader 5\\MQL5\\Experts\\mql5\\SuperEa\\lib\\SuperEa.dll";
            string error = GuiController.ShowForm(path, "AutoDialog");
        }
    }
}
