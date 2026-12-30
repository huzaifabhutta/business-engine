namespace Modules.Clothing.Sample;

/// <summary>One size and colour of an item.</summary>
public sealed record Variant(Guid VariantId, Guid ItemId, string Size, string Colour, decimal Price, decimal Sold);
