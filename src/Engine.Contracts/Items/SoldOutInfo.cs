namespace Engine.Contracts.Items;

/// <summary>Something that is sold out.</summary>
/// <param name="ItemId">The item.</param>
/// <param name="VariantId">Only this variant of it, or null for all of them.</param>
/// <param name="Until">When it can be ordered again, or null if somebody has to bring it back.</param>
public sealed record SoldOutInfo(Guid ItemId, Guid? VariantId, DateTimeOffset? Until);
