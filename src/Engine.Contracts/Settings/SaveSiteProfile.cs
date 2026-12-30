using Engine.Contracts.Commands;

namespace Engine.Contracts.Settings;

/// <summary>Corrects what a site says about itself. Bills that were already made keep what they said. Returns the version of the settings.</summary>
/// <param name="BusinessName">The name on receipts.</param>
/// <param name="SiteName">The name of this site.</param>
/// <param name="Address">The address on receipts.</param>
/// <param name="TaxRegistration">The number from the tax authority, or null.</param>
/// <param name="Language">The language of receipts, "en" or "ur".</param>
/// <param name="OperatorDiscountPercent">The largest discount that an operator can give alone, in percent of the full price.</param>
public sealed record SaveSiteProfile(
    string BusinessName, string SiteName, string Address, string? TaxRegistration, string Language, decimal OperatorDiscountPercent) : ICommand<int>;
