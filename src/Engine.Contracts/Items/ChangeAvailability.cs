using Engine.Contracts.Commands;

namespace Engine.Contracts.Items;

/// <summary>
/// Marks something as sold out at this site, or brings it back. New orders with it are refused. What was ordered before stays, and what a
/// customer already holds can always be sold.
/// </summary>
/// <param name="ItemId">The item.</param>
/// <param name="VariantId">Only this variant of it, or null for all of them.</param>
/// <param name="Availability">What it is from now on.</param>
public sealed record ChangeAvailability(Guid ItemId, Guid? VariantId, Availability Availability) : ICommand<Availability>;
