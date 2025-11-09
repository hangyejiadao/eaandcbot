using Newtonsoft.Json;

namespace BackGround.Models
{
    public class BackGroundJob
    {
        public string Cron { get; set; }


        public string Message { get; set; }


        public string Url { get; set; }



    }



    public class Execute
    {
        private readonly IHttpClientFactory _httpClientFactory;

        public Execute(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        public   async Task ExecuteAsync(  BackGroundJob item)
        {
         
            var _client = _httpClientFactory.CreateClient();
            var request = new HttpRequestMessage(HttpMethod.Post, item.Url);
            var _obj = new Rootobject()
            {
                text = new Text()
                {
                    content = item.Message
                }
            };
            var _json = JsonConvert.SerializeObject(_obj);
            var content = new StringContent(_json, null, "application/json");
            request.Content = content;
            var response = await _client.SendAsync(request);
        }
    }


    public class Rootobject
    {
        public string msgtype { get; set; } = "text";
        public Text text { get; set; }
    }

    public class Text
    {
        public string content { get; set; }
    }

}
