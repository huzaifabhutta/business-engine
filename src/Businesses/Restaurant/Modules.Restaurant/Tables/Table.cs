namespace Modules.Restaurant.Tables;

/// <summary>A table where guests sit.</summary>
/// <param name="TableId">Its ID.</param>
/// <param name="AreaId">The area it stands in.</param>
/// <param name="Name">What the staff call it, for example "12" or "Window".</param>
/// <param name="Seats">How many guests fit.</param>
/// <param name="IsActive">False when it is no longer used.</param>
public sealed record Table(Guid TableId, Guid AreaId, string Name, int Seats, bool IsActive);
