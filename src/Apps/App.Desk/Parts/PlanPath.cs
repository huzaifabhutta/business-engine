using System.Globalization;

namespace App.Desk.Parts;

/// <summary>Writes the outlines of simple shapes.</summary>
internal static class PlanPath
{
    /// <summary>A box, with round corners if there is a radius.</summary>
    public static string Box(double x, double y, double width, double height, double radius = 0)
    {
        var (right, bottom, r) = (x + width, y + height, radius);
        return r <= 0
            ? Write($"M{x} {y}H{right}V{bottom}H{x}Z")
            : Write($"M{x + r} {y}H{right - r}A{r} {r} 0 0 1 {right} {y + r}V{bottom - r}A{r} {r} 0 0 1 {right - r} {bottom}H{x + r}A{r} {r} 0 0 1 {x} {bottom - r}V{y + r}A{r} {r} 0 0 1 {x + r} {y}Z");
    }

    /// <summary>A box with round corners that is turned around a point.</summary>
    public static string TurnedBox(double x, double y, double width, double height, double radius, double degrees, double aroundX, double aroundY)
    {
        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
        var (right, bottom, r) = (x + width, y + height, radius);
        var arc = Write($"A{r} {r} 0 0 1 ");
        return $"M{At(x + r, y)}L{At(right - r, y)}{arc}{At(right, y + r)}L{At(right, bottom - r)}{arc}{At(right - r, bottom)}L{At(x + r, bottom)}{arc}{At(x, bottom - r)}L{At(x, y + r)}{arc}{At(x + r, y)}Z";

        string At(double px, double py)
        {
            var (dx, dy) = (px - aroundX, py - aroundY);
            return Write($"{Math.Round(aroundX + (dx * cos) - (dy * sin), 2)} {Math.Round(aroundY + (dx * sin) + (dy * cos), 2)}");
        }
    }

    /// <summary>A straight line.</summary>
    public static string Line(double x1, double y1, double x2, double y2) => Write($"M{x1} {y1}L{x2} {y2}");

    /// <summary>Numbers with a point, whatever language the computer speaks.</summary>
    public static string Write(FormattableString path) => path.ToString(CultureInfo.InvariantCulture);
}
