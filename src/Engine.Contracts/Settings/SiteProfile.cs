namespace Engine.Contracts.Settings;

/// <summary>What a site says about itself.</summary>
/// <param name="BusinessName">The name on receipts.</param>
/// <param name="SiteName">The name of this site.</param>
/// <param name="SiteCode">The site's part of the invoice number. It never changes, because old invoices have it.</param>
/// <param name="Address">The address on receipts.</param>
/// <param name="TaxRegistration">The number from the tax authority, or null.</param>
/// <param name="Language">The language of receipts.</param>
/// <param name="OperatorDiscountPercent">The largest discount that an operator can give alone, in percent of the full price.</param>
/// <param name="TaxAuthority">Who receives the tax.</param>
/// <param name="IsTest">Whether the site only tries things out.</param>
/// <param name="Today">The business day of now. A new rate cannot begin earlier.</param>
/// <param name="TaxRates">All rates, past and future, the newest first.</param>
public sealed record SiteProfile(
    string BusinessName, string SiteName, string SiteCode, string Address, string? TaxRegistration, string Language, decimal OperatorDiscountPercent,
    string TaxAuthority, bool IsTest, DateOnly Today, IReadOnlyList<SiteTaxRate> TaxRates)
{
    /// <summary>Whether this is changed online, and refused at the site.</summary>
    public bool IsManagedOnline { get; init; }
}
