using MailKit.Net.Smtp;
using Microsoft.Extensions.Configuration;
using MimeKit;

namespace BackGround.Models
{
    /// <summary>
    /// 定时任务配置项，对应 1.json 数组中的每个元素。
    /// </summary>
    public class BackGroundJob
    {
        /// <summary>
        /// Cron 表达式，定义任务执行时间。
        /// </summary>
        public string Cron { get; set; }

        /// <summary>
        /// 邮件正文内容。
        /// </summary>
        public string Message { get; set; }

        /// <summary>
        /// 收件人邮箱地址。
        /// </summary>
        public string ToEmail { get; set; }

        /// <summary>
        /// 邮件主题。
        /// </summary>
        public string Subject { get; set; }
    }

    /// <summary>
    /// 定时任务执行器：按配置发送邮件。
    /// </summary>
    public class Execute
    {
        private readonly IConfiguration _configuration;

        /// <summary>
        /// 构造执行器并注入配置。
        /// </summary>
        /// <param name="configuration">ASP.NET Core 配置根对象。</param>
        public Execute(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        /// <summary>
        /// 按配置项发送一封邮件。
        /// </summary>
        /// <param name="item">定时任务配置项。</param>
        public async Task ExecuteAsync(BackGroundJob item)
        {
            // 从配置读取发件账号信息
            var senderEmail = _configuration["MailSender:Email"];
            var authCode = _configuration["MailSender:AuthCode"];
            var smtpServer = _configuration["MailSender:SmtpServer"] ?? "smtp.qq.com";
            var port = int.TryParse(_configuration["MailSender:Port"], out var parsedPort) ? parsedPort : 465;
            var useSsl = !bool.TryParse(_configuration["MailSender:UseSsl"], out var parsedSsl) || parsedSsl;

            if (string.IsNullOrWhiteSpace(senderEmail) || string.IsNullOrWhiteSpace(authCode))
            {
                // 发件账号配置缺失，直接返回，不发送
                return;
            }

            // 未配置收件人或主题时使用默认值
            var toEmail = string.IsNullOrWhiteSpace(item.ToEmail) ? senderEmail : item.ToEmail;
            var subject = string.IsNullOrWhiteSpace(item.Subject) ? (item.Message ?? string.Empty) : item.Subject;

            var message = new MimeMessage();
            message.From.Add(MailboxAddress.Parse(senderEmail));
            message.To.Add(MailboxAddress.Parse(toEmail));
            message.Subject = subject;
            message.Body = new TextPart("plain")
            {
                Text = item.Message ?? string.Empty
            };

            using var client = new SmtpClient();
            await client.ConnectAsync(smtpServer, port, useSsl);
            await client.AuthenticateAsync(senderEmail, authCode);
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }
    }
}