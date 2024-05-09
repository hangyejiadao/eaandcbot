using System.Net.WebSockets;

using AngleSharp.Dom;
using AngleSharp.Html.Parser;

using Hedge;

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
            var tableSelect = doc.QuerySelectorAll("table");
            var trs = tableSelect.FirstOrDefault().QuerySelectorAll("tr");
            var list = new List<Order>();
            foreach (var item in trs)
            {
                var tds = item.QuerySelectorAll("td");
                var order = new Order();
                if (tds.Count() > 0)
                {
                    order.Ticket = tds[0].InnerHtml;
                    order.OpenTime = DateTime.Parse(tds[1].InnerHtml);
                    order.Type = tds[2].InnerHtml;
                    order.Size = tds[3].InnerHtml;
                    order.Item = tds[4].InnerHtml;
                    order.Price = double.Parse(tds[5].InnerHtml);
                    order.SL = tds[6].InnerHtml;
                    order.TP = tds[7].InnerHtml;
                    order.CloseTime = DateTime.Parse(tds[8].InnerHtml);
                    order.ClosePrice = double.Parse(tds[9].InnerHtml);
                    order.Commision = double.Parse((tds[10].InnerHtml));
                    order.Taxes = ((tds[11].InnerHtml));
                    order.Swap = ((tds[12].InnerHtml));
                    order.Profit = double.Parse((tds[13].InnerHtml.Replace(" ", "")));
                    list.Add(order);
                }

            }

            var a = list.OrderByDescending(x => x.OpenTime);
            Dictionary<Order, Order> dicts = new Dictionary<Order, Order>();
            var result = new List<DoubleOrder>();
            foreach (var item in a)
            {
                if (!dicts.ContainsKey(item)&&item.Item== "gbpjpy")
                {
                    dicts.Add(item, item);
                    var tem = a.Where(x =>x.Item== "eurjpy"&& Math.Abs((x.OpenTime - item.OpenTime).TotalSeconds) < 30 && x.Ticket != item.Ticket);
                    foreach (var iitem in tem)
                    {
                        if (!dicts.ContainsKey(iitem))
                        {
                            dicts.Add(iitem, iitem);
                        }

                    }
                    result.Add(new DoubleOrder()
                    {
                        MasterOrder = item,
                        SlaveOrders = tem.ToList()
                    });
                }
            }
            var buy = result.Where(x => x.MasterOrder.Type == "buy").ToList();
            var buyDiffValue = buy.Where(x=>x.SlaveOrders.Any()).Select(x =>new {Before=(x.MasterOrder.Price - x.SlaveOrders[0].Price ),After= (x.MasterOrder.ClosePrice  - x.SlaveOrders[0].ClosePrice),Profit=(x.MasterOrder.Profit+ x.SlaveOrders[0].Profit) }).ToList();
            var sell = result.Where(x => x.MasterOrder.Type == "sell").ToList();
            var sellDiffValue = sell.Where(x => x.SlaveOrders.Any()).Select(x => new { Before = (x.MasterOrder.Price - x.SlaveOrders[0].Price), After = (x.MasterOrder.ClosePrice - x.SlaveOrders[0].ClosePrice), Profit = (x.MasterOrder.Profit + x.SlaveOrders[0].Profit) }).ToList();
            Console.WriteLine();
        }




    }


    public class DoubleOrder
    {

        public Order MasterOrder { get; set; }


        public List<Order> SlaveOrders { get; set; }
    }
}