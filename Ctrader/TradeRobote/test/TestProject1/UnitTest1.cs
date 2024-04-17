using AngleSharp.Html.Parser;

namespace TestProject1
{
    [TestClass]
    public class UnitTest1
    {
        [TestMethod]
        public void TestMethod1()
        {

            var pase = new HtmlParser();

            var path = AppDomain.CurrentDomain.BaseDirectory + "data/" + "DetailedStatement.htm";
            var data = File.ReadAllText(path);
            var doc = pase.ParseDocument(data);
            var tableSelect= doc.QuerySelectorAll("table");

            Console.WriteLine();
        }
    }
}