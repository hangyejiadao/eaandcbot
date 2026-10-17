namespace OpenOrders.Data;

/// <summary>
/// Stores the complete context of an order submission for later trade review.
/// </summary>
public sealed class TradeOrderRecord
{
    /// <summary>Gets or sets the database identifier.</summary>
    public long Id { get; set; }
    /// <summary>Gets or sets the authenticated user name.</summary>
    public string UserName { get; set; } = string.Empty;
    /// <summary>Gets or sets the order submission time in UTC.</summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    /// <summary>Gets or sets the requested operation, such as Buy or DriftSell.</summary>
    public string Operation { get; set; } = string.Empty;
    /// <summary>Gets or sets the symbol.</summary>
    public string Symbol { get; set; } = string.Empty;
    /// <summary>Gets or sets the requested volume in lots.</summary>
    public double Lot { get; set; }
    /// <summary>Gets or sets the stop loss price.</summary>
    public double StopLossPrice { get; set; }
    /// <summary>Gets or sets the pending order price, when applicable.</summary>
    public double? PendingPrice { get; set; }
    /// <summary>Gets or sets the requested profit points, when applicable.</summary>
    public double? ProfitPoint { get; set; }
    /// <summary>Gets or sets the user's trade rationale.</summary>
    public string Reason { get; set; } = string.Empty;
    /// <summary>Gets or sets the market news context.</summary>
    public string News { get; set; } = string.Empty;
    /// <summary>Gets or sets the configured chart interval.</summary>
    public string ChartInterval { get; set; } = "60";
    /// <summary>Gets or sets the selected chart studies as JSON.</summary>
    public string StudiesJson { get; set; } = "[]";
    /// <summary>Gets or sets the exact request sent to the EA.</summary>
    public string EaRequest { get; set; } = string.Empty;
    /// <summary>Gets or sets the EA response.</summary>
    public string EaResponse { get; set; } = string.Empty;
    /// <summary>Gets or sets the local chart screenshot path, when available.</summary>
    public string? ScreenshotPath { get; set; }
    /// <summary>Gets or sets the public GitHub image URL, when uploaded.</summary>
    public string? ScreenshotUrl { get; set; }
    /// <summary>Gets or sets the review notes.</summary>
    public string ReviewNotes { get; set; } = string.Empty;
}
