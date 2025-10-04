using System.ComponentModel;

using Newtonsoft.Json;

namespace Algrithms {
    public static class NotifyHelper {

        /// <summary>
        /// 
        /// </summary>
        /// <returns></returns>
        public static async Task Send(NotifyWorkWechat dto) {

            switch (dto.SendType) {
                case SendType.WorkWechat:
                    var _content = new SendWorkWeChat() {
                        msgtype = "text",
                        text = new Text() {
                            content = dto.Content
                        }
                    };
                    var _json = JsonConvert.SerializeObject(_content);
                    if (!string.IsNullOrWhiteSpace(dto.Url)) {
                        await HttpUtilSingle.GetHttpClient().PostAsync(dto.Url, new StringContent(_json));
                    }
                    break;
                case SendType.DingDing:
                    break;
                default:
                    break;
            }
        }
    }


    public static class HttpUtilSingle {
        private static object _lock = new object();
        private static HttpClient _httpClient;
        public static HttpClient GetHttpClient() {
            if (_httpClient != null) {
                lock (_lock) {
                    if (_httpClient != null) {

                    } else {
                        _httpClient = new HttpClient();
                    }
                }

            } else {
                _httpClient = new HttpClient();
            }
            return _httpClient;
        }
    }

    public class NotifyWorkWechat {

        /// <summary>
        /// 内容
        /// </summary>
        public string Content { get; set; }

        /// <summary>
        /// Url
        /// </summary>
        public string Url { get; set; }


        public SendType SendType { get; set; }
    }



    public enum SendType {

        [Description("企业微信")]
        WorkWechat,


        [Description("钉钉")]
        DingDing,




    }


    public class SendWorkWeChat {
        public string msgtype { get; set; }
        public Text text { get; set; }
    }

    public class Text {
        public string content { get; set; }
    }



}
