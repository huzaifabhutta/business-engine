namespace Engine.Contracts.Reports;

/// <summary>The cash of one holder on one day.</summary>
/// <param name="SiteId">The site.</param>
/// <param name="BusinessDate">The business day.</param>
/// <param name="HolderId">The cash drawer or person.</param>
/// <param name="HolderName">Its name.</param>
/// <param name="OpeningFloat">What it started with.</param>
/// <param name="Sales">Received for sales.</param>
/// <param name="Refunds">Given back.</param>
/// <param name="PaidIn">Added for another reason.</param>
/// <param name="PaidOut">Taken out for another reason.</param>
/// <param name="Counted">What was counted at the closing, or null while the day is open.</param>
public sealed record ClosingRecord(
    Guid SiteId, DateOnly BusinessDate, Guid HolderId, string HolderName, decimal OpeningFloat, decimal Sales, decimal Refunds,
    decimal PaidIn, decimal PaidOut, decimal? Counted)
{
    /// <summary>What a drawer received from staff. For staff it is below zero, because they gave it away.</summary>
    public decimal Handovers { get; init; }
}
