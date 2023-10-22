using System.Collections.Generic;
using System.IO;
using System.Linq;

using Common;
using Common.Entities;
using Common.Helper;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Newtonsoft.Json;

namespace SuperEa.Tests
{
    [TestClass()]
    public class InteractionHelperTests
    {
        [TestMethod()]
        public void RunAutoDialogTest()
        {

            string path = @"D:\Program Files\MetaTrader 5\MQL5\Libraries";

            var files = Directory.GetFiles(path).ToList().Where(d => d.EndsWith("dll")).Select(x => new FileInfo(x).Name).Select(x => "#import  \"" + x + "\"");
            var data = string.Join("\r\n", files);
            System.Console.WriteLine(data);
        }


        [TestMethod()]
        public void TestA()
        {

          WebHelper.QiyeWx("123", "https://qyapi.weixin.qq.com/cgi-bin/webhook/send?key=97858adb-bb8a-4db0-9c90-7104f41e279f");
        }

        [TestMethod]
        public void TestB()
        {
            DemoTest a = new DemoTest()
            {
                Age = 1,
                Id = 1
            };
            DemoTest b = new DemoTest()
            {
                Age = 2,
                Id = 3
            };
            DemoTest c = new DemoTest()
            {
                Age = 2,
                Id = 3
            };
            var a1 = a.Equals(b);
            var a2 = b.Equals(c);
            Dictionary<DemoTest, int> arr = new Dictionary<DemoTest, int>();
            arr.Add(b, 2);
            var ddd = arr[c];



        }



        [TestMethod()]
        public void TestC()
        {
            StrategySummary dto = new StrategySummary()
            {

                Strategies = new List<Strategy>() {

                 new Strategy()
                }
            };
            var json = JsonConvert.SerializeObject(dto);

            //InteractionHelper.
        }
    }
    public class DemoTest
    {


        public int Id { get; set; }


        public int Age { get; set; }


        public override bool Equals(object obj)
        {
            if (obj is DemoTest entity)
            {
                if (Id == entity.Id && Age == entity.Age)
                {
                    return true;
                }
            }
            else
            {
                return false;
            }
            return base.Equals(obj);
        }


        public override string ToString()
        {
            return JsonConvert.SerializeObject(this, Formatting.Indented);
        }
    }






}