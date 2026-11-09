using System;
using System.IO;
using System.Net;
using System.Text;

namespace SuperEa
{
    /// <summary>
    /// 通用 HTTP 请求助手（供 EA 通过 MT5 的 .NET 互操作调用）。
    /// MT5 自带的 WebRequest 受终端「允许 WebRequest 请求以下 URL」名单限制，
    /// 在服务器终端上难以配通；DLL 的网络调用不受该名单限制，故 EA 的对外
    /// HTTP 请求（如授权校验）统一走这里。结果约定：仅 HTTP 200 视为成功；
    /// 其余情况返回 false，httpStatus 给出状态码（0 表示传输层失败、没有拿到
    /// 任何响应），response 给出响应正文或错误说明，供 EA 侧记录与判断。
    /// </summary>
    public static class HttpHelper
    {
        /// <summary>默认超时（毫秒）。</summary>
        private const int DefaultTimeoutMs = 10000;

        /// <summary>
        /// 以 application/json 方式 POST 一段 JSON 文本并取回响应正文。
        /// </summary>
        /// <param name="url">请求地址（https）。</param>
        /// <param name="json">要发送的 JSON 文本。</param>
        /// <param name="timeoutMs">超时（毫秒），非正数时用默认值。</param>
        /// <param name="response">成功时为响应正文；失败时为响应正文或错误说明。</param>
        /// <param name="httpStatus">HTTP 状态码；传输层失败（无响应）时为 0。</param>
        /// <returns>HTTP 200 时为 true，否则为 false。</returns>
        public static bool HttpPostJson(string url, string json, int timeoutMs, out string response, out int httpStatus)
        {
            return Send("POST", url, json, "application/json; charset=utf-8", timeoutMs, out response, out httpStatus);
        }

        /// <summary>
        /// GET 一个地址并取回响应正文。
        /// </summary>
        /// <param name="url">请求地址（https）。</param>
        /// <param name="timeoutMs">超时（毫秒），非正数时用默认值。</param>
        /// <param name="response">成功时为响应正文；失败时为响应正文或错误说明。</param>
        /// <param name="httpStatus">HTTP 状态码；传输层失败（无响应）时为 0。</param>
        /// <returns>HTTP 200 时为 true，否则为 false。</returns>
        public static bool HttpGet(string url, int timeoutMs, out string response, out int httpStatus)
        {
            return Send("GET", url, null, null, timeoutMs, out response, out httpStatus);
        }

        /// <summary>
        /// 发送一次 HTTP 请求并读取响应正文；任何异常都转成 false 返回，不向上抛。
        /// </summary>
        /// <param name="method">HTTP 方法（GET / POST）。</param>
        /// <param name="url">请求地址。</param>
        /// <param name="body">请求正文（GET 时为 null）。</param>
        /// <param name="contentType">请求正文类型（GET 时为 null）。</param>
        /// <param name="timeoutMs">超时（毫秒），非正数时用默认值。</param>
        /// <param name="response">响应正文或错误说明。</param>
        /// <param name="httpStatus">HTTP 状态码；无响应时为 0。</param>
        /// <returns>HTTP 200 时为 true，否则为 false。</returns>
        private static bool Send(string method, string url, string body, string contentType, int timeoutMs, out string response, out int httpStatus)
        {
            response = string.Empty;
            httpStatus = 0;
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                ServicePointManager.Expect100Continue = false;

                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = method;
                int timeout = timeoutMs > 0 ? timeoutMs : DefaultTimeoutMs;
                request.Timeout = timeout;
                request.ReadWriteTimeout = timeout;
                request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) SuperEa/1.0";
                request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

                if (body != null)
                {
                    byte[] payload = Encoding.UTF8.GetBytes(body);
                    request.ContentType = contentType;
                    request.ContentLength = payload.Length;
                    using (Stream stream = request.GetRequestStream())
                    {
                        stream.Write(payload, 0, payload.Length);
                    }
                }

                using (HttpWebResponse webResponse = (HttpWebResponse)request.GetResponse())
                {
                    httpStatus = (int)webResponse.StatusCode;
                    response = ReadBody(webResponse);
                    return httpStatus == 200;
                }
            }
            catch (WebException webException)
            {
                HttpWebResponse errorResponse = webException.Response as HttpWebResponse;
                if (errorResponse != null)
                {
                    using (errorResponse)
                    {
                        httpStatus = (int)errorResponse.StatusCode;
                        response = ReadBody(errorResponse);
                    }
                    return false;
                }
                response = webException.Message;
                return false;
            }
            catch (Exception exception)
            {
                response = exception.Message;
                return false;
            }
        }

        /// <summary>
        /// 以 UTF-8 读取响应正文（流为空时返回空串）。
        /// </summary>
        /// <param name="webResponse">HTTP 响应。</param>
        /// <returns>响应正文文本。</returns>
        private static string ReadBody(HttpWebResponse webResponse)
        {
            using (Stream stream = webResponse.GetResponseStream())
            {
                if (stream == null)
                {
                    return string.Empty;
                }
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }
    }
}
