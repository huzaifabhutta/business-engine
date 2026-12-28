namespace Engine.Contracts.Receipts;

/// <summary>Who sold, as it was at the time of sale.</summary>
/// <param name="BusinessName">The business.</param>
/// <param name="SiteName">The site.</param>
/// <param name="Address">The site's address.</param>
/// <param name="TaxRegistration">The tax registration number, if there is one.</param>
/// <param name="OperatorName">Who made the sale.</param>
public sealed record ReceiptHeader(
    string BusinessName, string SiteName, string Address, string? TaxRegistration, string OperatorName);
