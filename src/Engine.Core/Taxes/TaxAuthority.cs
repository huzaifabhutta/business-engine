namespace Engine.Core.Taxes;

/// <summary>A tax authority and its own way of calculating.</summary>
/// <param name="Code">For example "PRA".</param>
/// <param name="DiscountBasis">Whether a discount lowers the tax.</param>
public sealed record TaxAuthority(string Code, DiscountBasis DiscountBasis);
