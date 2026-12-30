namespace Modules.Restaurant.Tables;

/// <summary>Why a room cannot stay as it was drawn.</summary>
/// <param name="Name">What stands wrong.</param>
/// <param name="Other">What it is in the way of, or null if it is outside the room.</param>
internal sealed record RoomProblem(string Name, string? Other);
