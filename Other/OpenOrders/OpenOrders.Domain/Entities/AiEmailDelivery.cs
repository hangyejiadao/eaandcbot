namespace OpenOrders.Domain.Entities;

/// <summary>保存邮件提交回执和同轮去重标识，不保存 SMTP 密码或邮件正文。</summary>
public sealed class AiEmailDelivery
{
    /// <summary>本次投递的唯一回执编号。</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>发起投递的已认证用户。</summary>
    public string UserName { get; set; } = "";

    /// <summary>配置、来源消息及邮件内容的摘要，阻止同轮重复发送。</summary>
    public string DeduplicationKey { get; set; } = "";

    /// <summary>实际使用的本人邮件配置编号。</summary>
    public int ConfigurationId { get; set; }

    /// <summary>提交时固定的收件地址。</summary>
    public string ToAddress { get; set; } = "";

    /// <summary>sending 表示处理中，sent 表示 SMTP 已接受，unconfirmed 表示未获确认。</summary>
    public string Status { get; set; } = "sending";

    /// <summary>不含密码、服务器原始响应或邮件正文的结果说明。</summary>
    public string Message { get; set; } = "邮件正在提交，请勿重复发送。";

    /// <summary>认领投递操作的 UTC 时间。</summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
