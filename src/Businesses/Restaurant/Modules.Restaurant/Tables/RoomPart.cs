namespace Modules.Restaurant.Tables;

/// <summary>A wall, door, counter or kitchen, so that the staff recognise the room.</summary>
/// <param name="PartId">Its ID.</param>
/// <param name="AreaId">The area it belongs to.</param>
/// <param name="Kind">What it is.</param>
/// <param name="X">The left edge, in the units of <see cref="Room"/>.</param>
/// <param name="Y">The upper edge.</param>
/// <param name="Width">Its width.</param>
/// <param name="Height">Its height.</param>
public sealed record RoomPart(Guid PartId, Guid AreaId, RoomPartKind Kind, int X, int Y, int Width, int Height);
