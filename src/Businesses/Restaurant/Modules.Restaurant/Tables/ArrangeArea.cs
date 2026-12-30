using Engine.Contracts.Commands;

namespace Modules.Restaurant.Tables;

/// <summary>Saves everything that stands in one area at once, or nothing of it. Returns the ID of the area.</summary>
/// <param name="AreaId">The area.</param>
/// <param name="Tables">Its tables with their places. New ones have a new ID.</param>
/// <param name="Parts">Its walls, doors, counters and kitchens. Any that are missing here are taken away.</param>
/// <param name="Removed">
/// The tables that are no longer used. They are named, so that nobody loses a table that somebody else added in the meantime.
/// </param>
public sealed record ArrangeArea(Guid AreaId, IReadOnlyList<Table> Tables, IReadOnlyList<RoomPart> Parts, IReadOnlyList<Guid> Removed) : ICommand<Guid>;
