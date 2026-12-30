using App.Desk.Parts;
using App.Desk.Words;
using Modules.Restaurant.Tables;

namespace Screens.Restaurant;

/// <summary>Draws a room as somebody arranged it, with the same numbers as the browser.</summary>
internal static class RoomPlan
{
    /// <summary>A seat is this long along the table, and this deep.</summary>
    private const double SeatLength = 30;
    private const double SeatDepth = 12;
    private const double SeatCorner = 5;

    /// <summary>Tables farther apart get no line, because it would look as if others between them belong to it.</summary>
    private const double Farthest = 130;
    private const double Beside = 22;
    private const int Steps = 20;

    /// <summary>The outer wall: where its middle runs, and how wide it is.</summary>
    private const double WallX = 20;
    private const double WallY = 14;
    private const double WallWidth = 12;

    /// <summary>Something narrower has its name written upright.</summary>
    private const double Narrow = 100;

    /// <param name="area">The room.</param>
    /// <param name="tables">The tables that stand there, each with its state.</param>
    /// <param name="parts">Walls, doors, counters and kitchens.</param>
    /// <param name="joined">Tables where the same guests sit, each time with the state of their order.</param>
    /// <param name="words">The words of the app.</param>
    public static PlanPage Draw(
        Area area, IReadOnlyList<(Table Table, RowTone Tone)> tables, IEnumerable<RoomPart> parts, IEnumerable<(IReadOnlyCollection<Guid> Tables, RowTone Tone)> joined, DeskWords words)
    {
        Table[] all = [.. tables.Select(t => t.Table)];
        return new PlanPage(
            area.Name, Room.Width, Room.Height,
            [
                new PlanShape(PlanShapeKind.Outline, PlanPath.Box(WallX, WallY, Room.Width - (2 * WallX), Room.Height - (2 * WallY))),
                .. parts.SelectMany(p => Draw(p, words)),
                .. joined.SelectMany(j => LinksOf([.. all.Where(t => j.Tables.Contains(t.TableId))], all).Select(path => new PlanShape(PlanShapeKind.Link, path) { Tone = j.Tone })),
                .. tables.SelectMany(t => SeatsOf(t.Table).Select(path => new PlanShape(PlanShapeKind.Seat, path) { Tone = t.Tone })),
            ]);
    }

    /// <summary>Where a table stands, or null if the room was too full for it.</summary>
    public static RowSpot? SpotOf(Table table) => BlockOf(table) is { } block
        ? new RowSpot(block.X, block.Y, block.Width, block.Height) { IsRound = table.Place!.Shape == TableShape.Round }
        : null;

    private static PlanShape[] Draw(RoomPart part, DeskWords words)
    {
        var (x, y, width, height) = ((double)part.X, (double)part.Y, (double)part.Width, (double)part.Height);
        return part.Kind switch
        {
            RoomPartKind.Door => DrawDoor(x, y, width),
            RoomPartKind.Wall => [new PlanShape(PlanShapeKind.Wall, PlanPath.Box(x, y, width, height))],
            _ =>
            [
                new PlanShape(PlanShapeKind.Fixture, PlanPath.Box(x, y, width, height))
                {
                    Label = new PlanLabel(words[$"part.{part.Kind}"], x + (width / 2), y + (height / 2), height > width && width < Narrow),
                },
            ],
        };
    }

    /// <summary>A gap in the outer wall, and the way in which the door swings into the room.</summary>
    private static PlanShape[] DrawDoor(double x, double y, double size)
    {
        var (right, bottom) = (Room.Width - WallX, Room.Height - WallY);
        var (gap, swing) = (y <= 10, y >= bottom - size, x < Room.Width / 2) switch
        {
            (true, _, _) => (PlanPath.Box(x, WallY - (WallWidth / 2), size, WallWidth), PlanPath.Write($"M{x} {WallY}V{WallY + size}A{size} {size} 0 0 0 {x + size} {WallY}")),
            (_, true, _) => (PlanPath.Box(x, bottom - (WallWidth / 2), size, WallWidth), PlanPath.Write($"M{x} {bottom}V{bottom - size}A{size} {size} 0 0 1 {x + size} {bottom}")),
            (_, _, true) => (PlanPath.Box(WallX - (WallWidth / 2), y, WallWidth, size), PlanPath.Write($"M{WallX} {y + size}H{WallX + size}A{size} {size} 0 0 0 {WallX} {y}")),
            _ => (PlanPath.Box(right - (WallWidth / 2), y, WallWidth, size), PlanPath.Write($"M{right} {y + size}H{right - size}A{size} {size} 0 0 1 {right} {y}")),
        };
        return [new PlanShape(PlanShapeKind.Gap, gap), new PlanShape(PlanShapeKind.Thin, swing)];
    }

    /// <summary>Guests sit along two sides of a table, or all around a round one.</summary>
    private static IEnumerable<string> SeatsOf(Table table)
    {
        if (BlockOf(table) is not { } block) yield break;
        var (x, y, width, height) = block;
        var first = (table.Seats + 1) / 2;
        for (var i = 0; i < table.Seats; i++)
        {
            if (table.Place!.Shape == TableShape.Round)
            {
                var (middleX, middleY) = block.Middle;
                yield return PlanPath.TurnedBox(middleX - (SeatLength / 2), y - 17, SeatLength, SeatDepth, SeatCorner, 360.0 / table.Seats * i, middleX, middleY);
                continue;
            }

            var isFirst = i < first;
            var along = isFirst ? (i + 0.5) / first : (i - first + 0.5) / (table.Seats - first);
            yield return table.Place.IsTurned
                ? PlanPath.Box(isFirst ? x - 17 : x + width + 5, Math.Round(y + (height * along) - (SeatLength / 2), 2), SeatDepth, SeatLength, SeatCorner)
                : PlanPath.Box(Math.Round(x + (width * along) - (SeatLength / 2), 2), isFirst ? y - 17 : y + height + 5, SeatLength, SeatDepth, SeatCorner);
        }
    }

    /// <summary>The shortest way to connect tables. Only neighbours get a line.</summary>
    private static IEnumerable<string> LinksOf(IReadOnlyList<Table> together, IReadOnlyList<Table> all)
    {
        List<Block> rest = [.. together.Select(BlockOf).OfType<Block>()];
        Block[] others = [.. all.Except(together).Select(BlockOf).OfType<Block>()];
        if (rest.Count < 2) yield break;
        List<Block> done = [rest[0]];
        rest.RemoveAt(0);
        while (rest.Count > 0)
        {
            var (from, to) = done.SelectMany(_ => rest, (a, b) => (From: a, To: b)).MinBy(pair => pair.From.WayTo(pair.To));
            done.Add(to);
            rest.Remove(to);
            if (from.GapTo(to) > Farthest || others.Any(o => IsCrossed(from, to, o))) continue;
            yield return PlanPath.Line(from.Middle.X, from.Middle.Y, to.Middle.X, to.Middle.Y);
        }
    }

    private static bool IsCrossed(Block a, Block b, Block other) => Enumerable.Range(0, Steps + 1).Any(i =>
    {
        var x = a.Middle.X + ((b.Middle.X - a.Middle.X) * i / Steps);
        var y = a.Middle.Y + ((b.Middle.Y - a.Middle.Y) * i / Steps);
        return x > other.X - Beside && x < other.X + other.Width + Beside && y > other.Y - Beside && y < other.Y + other.Height + Beside;
    });

    private static Block? BlockOf(Table table)
    {
        if (table.Place is not { } place) return null;
        var (width, height) = Room.SizeOf(table.Seats, place.Shape, place.IsTurned);
        return new Block(place.X, place.Y, width, height);
    }

    private readonly record struct Block(double X, double Y, double Width, double Height)
    {
        public (double X, double Y) Middle => (X + (Width / 2), Y + (Height / 2));

        public double WayTo(Block other) => Math.Sqrt(Math.Pow(Middle.X - other.Middle.X, 2) + Math.Pow(Middle.Y - other.Middle.Y, 2));

        public double GapTo(Block other) => Math.Max(
            Math.Max(X - other.X - other.Width, other.X - X - Width),
            Math.Max(Y - other.Y - other.Height, other.Y - Y - Height));
    }
}
