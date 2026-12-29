namespace Engine.Runtime.Items;

/// <summary>Something that a site cannot sell at the moment.</summary>
/// <param name="ItemId">The item.</param>
/// <param name="VariantId">Only this variant of it, or null for all of them.</param>
/// <param name="EndsAt">When it can be ordered again, or null if somebody has to bring it back.</param>
/// <param name="MarkedAt">When somebody marked it.</param>
/// <param name="UserId">Who did.</param>
public sealed record SoldOut(Guid ItemId, Guid? VariantId, DateTimeOffset? EndsAt, DateTimeOffset MarkedAt, Guid UserId);
