namespace Modules.Restaurant.Tables;

/// <summary>Where a table stands in its room, and how. Its size follows from its seats and shape.</summary>
/// <param name="X">The left edge, in the units of <see cref="Room"/>.</param>
/// <param name="Y">The upper edge.</param>
/// <param name="Shape">Straight or round.</param>
/// <param name="IsTurned">True if a straight table stands upright, so that guests sit on its left and right.</param>
public sealed record TablePlace(int X, int Y, TableShape Shape, bool IsTurned);
