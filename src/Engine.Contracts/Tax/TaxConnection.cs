namespace Engine.Contracts.Tax;

/// <summary>The answer to <see cref="ReadTaxConnection"/>. It holds no sales.</summary>
/// <param name="Authority">Who receives the invoices.</param>
/// <param name="IsSupported">Whether this program can send to that authority.</param>
/// <param name="IsTest">Whether the site is still trying things out.</param>
/// <param name="TaxRegistration">The number of the business that stands on receipts, or null. An owner changes it with the business profile.</param>
/// <param name="Stations">Every device that takes payments.</param>
/// <param name="Categories">Every kind of tax that an item in use has.</param>
/// <param name="IsConnected">Whether invoices are sent to the authority, or wait for a missing number or code.</param>
/// <param name="AreRatesConfirmed">Whether somebody confirmed the tax rates of today. Real sales need that.</param>
public sealed record TaxConnection(
    string Authority, bool IsSupported, bool IsTest, string? TaxRegistration, IReadOnlyList<TaxStation> Stations, IReadOnlyList<TaxCategoryCode> Categories,
    bool IsConnected, bool AreRatesConfirmed);
