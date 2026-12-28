namespace Engine.Core.Billing;

/// <summary>Whether a price already includes tax.</summary>
public enum PriceBasis
{
    /// <summary>Tax is added on top.</summary>
    ExcludesTax,

    /// <summary>Tax is inside the price.</summary>
    IncludesTax,
}
