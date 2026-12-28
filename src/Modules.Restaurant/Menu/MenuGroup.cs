namespace Modules.Restaurant.Menu;

/// <summary>A part of the menu, such as BBQ or drinks.</summary>
/// <param name="GroupId">Its ID.</param>
/// <param name="Name">Its name.</param>
/// <param name="Position">Groups are shown in this order.</param>
/// <param name="IsActive">False hides the group with all its dishes.</param>
public sealed record MenuGroup(Guid GroupId, string Name, int Position, bool IsActive);
