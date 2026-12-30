using Engine.Core.Taxes;

namespace App.Desk.Start;

/// <summary>Who receives the tax in a part of the country.</summary>
/// <param name="Code">The authority, for example "PRA".</param>
/// <param name="Basis">Whether a discount lowers the tax.</param>
/// <param name="Cash">The rate in percent that is suggested for cash, or null if nobody looked it up yet.</param>
/// <param name="Digital">The same for cards, wallets and QR codes.</param>
internal sealed record TaxArea(string Code, DiscountBasis Basis, decimal? Cash = null, decimal? Digital = null)
{
    /// <summary>All of them. A rate that is not certain is left out, because a wrong one would not be noticed.</summary>
    public static IReadOnlyList<TaxArea> All { get; } =
    [
        new("PRA", DiscountBasis.TaxAfterDiscount, 16, 8),
        new("SRB", DiscountBasis.TaxBeforeDiscount, 15),
        new("KPRA", DiscountBasis.TaxAfterDiscount),
        new("BRA", DiscountBasis.TaxAfterDiscount),
        new("FBR", DiscountBasis.TaxAfterDiscount),
    ];
}
