using Engine.Contracts.Catalog;

namespace Modules.Restaurant.Menu;

/// <summary>A part of the menu, such as BBQ or drinks.</summary>
/// <param name="GroupId">Its ID.</param>
/// <param name="Name">Its name.</param>
/// <param name="Position">Groups are shown in this order.</param>
/// <param name="IsActive">False hides the group with all its dishes.</param>
public sealed record MenuGroup(Guid GroupId, string Name, int Position, bool IsActive)
{
    /// <summary>Its name in the second language of the business, or null.</summary>
    public string? SecondName { get; init; }

    /// <summary>The colour of its dishes on every screen, or null.</summary>
    public GroupColor? Color { get; init; }
}
