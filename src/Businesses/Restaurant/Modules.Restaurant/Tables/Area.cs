namespace Modules.Restaurant.Tables;

/// <summary>A part of the restaurant, such as the hall, the roof or the family section.</summary>
/// <param name="AreaId">Its ID.</param>
/// <param name="Name">Its name.</param>
/// <param name="Position">Areas are shown in this order.</param>
/// <param name="IsActive">False when it is no longer used.</param>
public sealed record Area(Guid AreaId, string Name, int Position, bool IsActive);
