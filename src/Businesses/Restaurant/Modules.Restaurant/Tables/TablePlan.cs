namespace Modules.Restaurant.Tables;

/// <summary>Where guests can sit.</summary>
/// <param name="Areas">In the order in which they are shown.</param>
/// <param name="Tables">By name within their area, so that 2 comes before 10.</param>
public sealed record TablePlan(IReadOnlyList<Area> Areas, IReadOnlyList<Table> Tables)
{
    /// <summary>The walls, doors, counters and kitchens of all areas.</summary>
    public IReadOnlyList<RoomPart> Parts { get; init; } = [];
}
