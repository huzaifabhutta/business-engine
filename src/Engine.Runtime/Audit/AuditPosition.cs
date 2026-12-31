using System.Globalization;
using Engine.Core.Refusals;

namespace Engine.Runtime.Audit;

/// <summary>A place in the log of a site, to which several computers wrote.</summary>
/// <param name="At">When the entry was written.</param>
/// <param name="NodeId">The computer that wrote it.</param>
/// <param name="Sequence">Its number there.</param>
public sealed record AuditPosition(DateTimeOffset At, Guid NodeId, long Sequence)
{
    /// <summary>Reads what <see cref="ToString"/> wrote.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The place.</returns>
    public static AuditPosition Parse(string text)
    {
        var parts = text.Split('_');
        return parts.Length == 3
            && long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) && ticks <= DateTimeOffset.MaxValue.Ticks
            && Guid.TryParse(parts[1], out var node)
            && long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var sequence)
                ? new(new DateTimeOffset(ticks, TimeSpan.Zero), node, sequence)
                : throw new RefusedException("activity.place-unknown", "This place in the log does not exist. Begin again.");
    }

    /// <summary>Writes it as one word.</summary>
    /// <returns>For example "638712345678901234_0b7a4a537c0e4b578a863f8f3b0f7a11_17".</returns>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{At.UtcTicks}_{NodeId:N}_{Sequence}");
}
