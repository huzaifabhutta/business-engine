namespace Engine.Core.Taxes;

/// <summary>Whether a discount lowers the tax. Authorities differ.</summary>
public enum DiscountBasis
{
    /// <summary>Tax is calculated on what is left after the discount.</summary>
    TaxAfterDiscount,

    /// <summary>Tax is calculated on the full amount, and then the discount is subtracted.</summary>
    TaxBeforeDiscount,
}
