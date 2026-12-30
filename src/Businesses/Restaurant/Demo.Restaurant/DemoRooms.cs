using Modules.Restaurant.Tables;

namespace Demo.Restaurant;

/// <summary>How the rooms of the invented restaurant are arranged.</summary>
internal static class DemoRooms
{
    /// <summary>The rooms with the seats of their tables, where each table stands, and what else is there.</summary>
    public static IReadOnlyList<(string Name, int Seats, TablePlace[] Tables, (RoomPartKind Kind, int X, int Y, int Width, int Height)[] Parts)> All { get; } =
    [
        ("Hall", 4,
            [At(60, 60), At(230, 60), At(400, 60), At(570, 60), At(60, 220), At(230, 220), At(400, 220), At(570, 220), Round(62, 400), Round(232, 400)],
            [(RoomPartKind.Kitchen, 734, 24, 200, 110), (RoomPartKind.Counter, 734, 210, 200, 70), (RoomPartKind.Door, 612, 514, 62, 62)]),
        ("Family Hall", 6,
            [At(60, 60), At(310, 60), At(560, 60), At(60, 400), At(310, 400), Round(600, 390)],
            [(RoomPartKind.Wall, 254, 24, 10, 170), (RoomPartKind.Wall, 504, 24, 10, 170), (RoomPartKind.Wall, 254, 360, 10, 200), (RoomPartKind.Door, 882, 276, 62, 62)]),
        ("Roof", 4,
            [Round(80, 80), Round(290, 80), Round(500, 80), Round(80, 360), Round(290, 360), Round(500, 360)],
            [(RoomPartKind.Counter, 770, 80, 70, 260), (RoomPartKind.Door, 882, 444, 62, 62)]),
    ];

    private static TablePlace At(int x, int y) => new(x, y, TableShape.Straight, false);

    private static TablePlace Round(int x, int y) => new(x, y, TableShape.Round, false);
}
