namespace Test
{
    public class Tests
    {
        [SetUp]
        public void Setup()
        {
        }

        [Test]
        public void Test1()
        {
            var path = AppDomain.CurrentDomain.BaseDirectory + "data/" + "DetailedStatement.htm";
            var data = File.ReadAllText(path);
            

        }
    }
}