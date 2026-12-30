namespace Modules.Restaurant.Tables;

/// <summary>
/// The rules of a drawn room. Every area has the same size in units of its own, and each screen draws them as large as it can. The page
/// that arranges a room uses the same numbers.
/// </summary>
public static class Room
{
    /// <summary>The width of every room.</summary>
    public const int Width = 960;

    /// <summary>The height of every room.</summary>
    public const int Height = 590;

    /// <summary>The space between the drawn edge and the inner side of the walls.</summary>
    private const int WallX = 18;
    private const int WallY = 12;

    /// <summary>What the chairs of a table need on each side.</summary>
    private const int Chairs = 19;

    /// <summary>Two neighbours can share a little of that space.</summary>
    private const int Shared = 14;

    private const int SeatLength = 50;
    private const int Depth = 76;

    /// <summary>The space between tables that get a place by themselves. If they do not all fit so, they stand closer.</summary>
    private static readonly int[] Gaps = [64, 40, 24];

    /// <summary>How large a table is drawn.</summary>
    /// <param name="seats">How many guests fit.</param>
    /// <param name="shape">Straight or round.</param>
    /// <param name="isTurned">Whether a straight table stands upright.</param>
    /// <returns>The size, in the units of the room.</returns>
    public static (int Width, int Height) SizeOf(int seats, TableShape shape, bool isTurned)
    {
        // Nobody has such large tables. They must still fit into the room, or they could never be placed.
        if (shape == TableShape.Round)
        {
            var across = Math.Min(72 + (seats * 5), 500);
            return (across, across);
        }

        var length = Math.Max(Depth, ((seats + 1) / 2 * SeatLength) - 4);
        return isTurned ? (Depth, Math.Min(length, 500)) : (Math.Min(length, 850), Depth);
    }

    /// <summary>Finds what stands in the way of something else, or outside the room.</summary>
    /// <returns>The first problem, or null if all is well.</returns>
    internal static RoomProblem? FindProblem(IReadOnlyList<Table> tables, IReadOnlyList<RoomPart> parts)
    {
        Block[] all = [.. tables.Where(t => t.Place is not null).Select(t => Block.Of(t, t.Place!)), .. parts.Select(Block.Of)];
        for (var i = 0; i < all.Length; i++)
        {
            if (all[i].IsOutside) return new RoomProblem(all[i].Name, null);
            for (var j = 0; j < i; j++)
            {
                if (all[i].IsInTheWayOf(all[j])) return new RoomProblem(all[i].Name, all[j].Name);
            }
        }

        return null;
    }

    /// <summary>
    /// Gives a place to every table that has none, always the same one for the same room. A table stays without a place if the room is full.
    /// </summary>
    /// <param name="tables">The tables of one area, in the order in which they get a place.</param>
    /// <param name="parts">What else stands there.</param>
    internal static IReadOnlyList<Table> PlaceAll(IReadOnlyList<Table> tables, IReadOnlyList<RoomPart> parts)
    {
        if (tables.All(t => t.Place is not null)) return tables;
        var placed = tables;
        foreach (var gap in Gaps)
        {
            placed = PlaceAll(tables, parts, gap);
            if (placed.All(t => t.Place is not null)) break;
        }

        return placed;
    }

    private static List<Table> PlaceAll(IReadOnlyList<Table> tables, IReadOnlyList<RoomPart> parts, int gap)
    {
        List<Block> taken = [.. tables.Where(t => t.Place is not null).Select(t => Block.Of(t, t.Place!)), .. parts.Select(Block.Of)];
        var placed = new List<Table>();
        foreach (var table in tables)
        {
            var place = table.Place ?? FindFree(table, taken, gap);
            if (table.Place is null && place is not null) taken.Add(Block.Of(table, place));
            placed.Add(table with { Place = place });
        }

        return placed;
    }

    private static TablePlace? FindFree(Table table, List<Block> taken, int gap)
    {
        for (var y = 36; y <= 540; y += 12)
        {
            for (var x = 42; x <= 900; x += 12)
            {
                var place = new TablePlace(x, y, TableShape.Straight, false);
                var block = Block.Of(table, place);
                if (!block.IsOutside && !taken.Any(t => block.IsCloserThan(gap, t) || block.IsInTheWayOf(t))) return place;
            }
        }

        return null;
    }

    /// <summary>Something with a place and a size.</summary>
    private readonly record struct Block(string Name, RoomPartKind? Kind, int X, int Y, int Width, int Height)
    {
        public bool IsOutside => Kind == RoomPartKind.Door
            ? X < 0 || Y < 0 || X + Width > Room.Width || Y + Height > Room.Height
            : X - Space < WallX || Y - Space < WallY || X + Width + Space > Room.Width - WallX || Y + Height + Space > Room.Height - WallY;

        private int Space => Kind is null ? Chairs : 0;

        public static Block Of(Table table, TablePlace place)
        {
            var (width, height) = SizeOf(table.Seats, place.Shape, place.IsTurned);
            return new Block(table.Name, null, place.X, place.Y, width, height);
        }

        public static Block Of(RoomPart part) => new($"{part.Kind}", part.Kind, part.X, part.Y, part.Width, part.Height);

        /// <summary>Walls and counters can touch. Only a table needs the space in front of a door.</summary>
        public bool IsInTheWayOf(Block other) =>
            !(Kind is not null && other.Kind is not null && (Kind == RoomPartKind.Door || other.Kind == RoomPartKind.Door))
            && IsCloserThan(Math.Max(0, Space + other.Space - Shared), other);

        public bool IsCloserThan(int gap, Block other) =>
            X < other.X + other.Width + gap && other.X < X + Width + gap && Y < other.Y + other.Height + gap && other.Y < Y + Height + gap;
    }
}
