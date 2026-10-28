namespace OpenOrders.Domain.Entities;

/// <summary>保存自动交易的一轮完整决策记录：上下文、模型原始输出、风控判定与执行结果，供事后回放。</summary>
public sealed class AutoTradeRunLog
{
    /// <summary>运行记录的唯一编号。</summary>
    public long Id { get; set; }

    /// <summary>所属自动交易配置编号。</summary>
    public int ConfigId { get; set; }

    /// <summary>配置所属的已认证用户名。</summary>
    public string UserName { get; set; } = "";

    /// <summary>本轮开始的 UTC 时间。</summary>
    public DateTime StartedUtc { get; set; }

    /// <summary>本轮完成的 UTC 时间；执行中为空。</summary>
    public DateTime? FinishedUtc { get; set; }

    /// <summary>本轮结果：executed 已下单、hold 模型观望、rejected 风控拒绝、failed 执行失败。</summary>
    public string Outcome { get; set; } = "";

    /// <summary>模型决策动作：buy、sell 或 hold；未能取得决策时为空。</summary>
    public string? Action { get; set; }

    /// <summary>模型自报的置信度（0 到 1）；未能取得决策时为空。</summary>
    public double? Confidence { get; set; }

    /// <summary>模型给出的决策理由或系统记录的本轮说明，最多 2000 个字符。</summary>
    public string Reason { get; set; } = "";

    /// <summary>本轮发送给模型的行情上下文全文（截断保存），用于复盘模型当时看到的数据。</summary>
    public string ContextText { get; set; } = "";

    /// <summary>模型返回的原始文本（截断保存），用于核查解析与决策质量。</summary>
    public string ModelOutput { get; set; } = "";

    /// <summary>风控判定说明：通过项、拒绝原因或下单后核对结论。</summary>
    public string RiskNote { get; set; } = "";

    /// <summary>实际发送给 EA 的请求文本；未下单时为空。</summary>
    public string? EaRequest { get; set; }

    /// <summary>EA 返回的响应文本；未下单时为空。</summary>
    public string? EaResponse { get; set; }

    /// <summary>下单后生成的交易记录编号；未下单时为空。</summary>
    public long? TradeOrderRecordId { get; set; }

    /// <summary>失败原因摘要；成功或正常结束时为空。</summary>
    public string? Error { get; set; }
}
