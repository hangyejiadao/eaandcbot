using AngleSharp.Dom;
using AngleSharp;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using Xunit;
using System.Threading.Tasks;
using System.Linq;

namespace TestProject
{
    public class UnitTest1
    {
        [Fact]
        public void Test1()
        {
            float account = 1000f;
            var rate = 0.1f / (account * 10f / 100f);
            var id = 1;
        }
        [Fact]
        public void Test2()
        {
            SortedDictionary<double, double> sort = new SortedDictionary<double, double>();
            sort.Add(1, 2);
            sort.Add(2, 3);

            sort.Add(998, 12);
            sort.Add(12, 12);
            sort.Add(13, 12);
            Console.WriteLine(123);
        }


        [Fact]
        public async Task Test3Async()
        {
            string pat = AppDomain.CurrentDomain.BaseDirectory + "data/" + "DetailedStatement.htm";
            var cd = File.ReadAllText(pat);
            IConfiguration config = Configuration.Default.WithDefaultLoader();
            string address = "https://en.wikipedia.org/wiki/List_of_The_Big_Bang_Theory_episodes";
            IBrowsingContext context = BrowsingContext.New(config);
            IDocument document = await context.OpenAsync(address);
            string cellSelector = "tr.vevent td:nth-child(3)";
            IHtmlCollection<IElement> cells = document.QuerySelectorAll(cellSelector);
            IEnumerable<string> titles = cells.Select(m => m.TextContent);

        }

    }

    public enum TestENum
    {
        [Description("adsf")]
        A

    }
}