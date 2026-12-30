namespace Modules.Restaurant.Tables;

/// <summary>What stands in a room besides tables.</summary>
public enum RoomPartKind
{
    /// <summary>A wall inside the room.</summary>
    Wall,

    /// <summary>A door in one of the outer walls.</summary>
    Door,

    /// <summary>A counter or bar.</summary>
    Counter,

    /// <summary>The kitchen, or its window.</summary>
    Kitchen,
}
