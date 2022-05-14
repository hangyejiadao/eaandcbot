using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

using Newtonsoft.Json;

namespace Common {
    public static class WebHelper { 
        public static string QiyeWx(string data, string url) {
            var sd = new QyWxMsg() {
                text = new Text() {
                    content = data
                }
            };
            var json = JsonConvert.SerializeObject(sd);
            var bytes = System.Text.Encoding.UTF8.GetBytes(json); 
            WebClient wc = new WebClient();
            var result = wc.UploadData(url, "Post", bytes);
            var res = BitConverter.ToString(result);
            return res;
        }
 

    }


    public class QyWxMsg {
        public string msgtype { get; set; } = "text";
        public Text text { get; set; }
    }

    public class Text {
        public string content { get; set; }
    }

}
