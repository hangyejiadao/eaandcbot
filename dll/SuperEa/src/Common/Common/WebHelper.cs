using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using HZH_Controls.Controls;

using Newtonsoft.Json;

namespace Common
{
    public static class WebHelper
    {
        private static WebClient wc = new WebClient();
        public static void QiyeWx(string data, string url)
        {
            new Thread(() =>
            {


                try
                {

                    var sd = new QyWxMsg()
                    {
                        text = new Text()
                        {
                            content = data
                        }
                    };
                    var json = JsonConvert.SerializeObject(sd);
                    var bytes = System.Text.Encoding.UTF8.GetBytes(json);
                    var result = wc.UploadData(url, "Post", bytes);
                    var res = System.Text.Encoding.UTF8.GetString(result);
                  //  return res;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("发送失败");
                //    return ex.Message;
                }
            }).Start();
        }


    }


    public class QyWxMsg
    {
        public string msgtype { get; set; } = "text";
        public Text text { get; set; }
    }

    public class Text
    {
        public string content { get; set; }
    }

}
