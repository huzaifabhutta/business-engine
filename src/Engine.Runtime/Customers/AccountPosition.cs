using System.Globalization;
using Engine.Core.Refusals;

namespace Engine.Runtime.Customers;

/// <summary>A place in the account of a customer.</summary>
/// <param name="At">When the entry happened.</param>
/// <param name="EntryId">The entry.</param>
public sealed record AccountPosition(DateTimeOffset At, Guid EntryId)
{
    /// <summary>Reads what <see cref="ToString"/> wrote.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The place.</returns>
    public static AccountPosition Parse(string text)
    {
        var parts = text.Split('_');
        return parts.Length == 2
            && long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) && ticks <= DateTimeOffset.MaxValue.Ticks
            && Guid.TryParse(parts[1], out var entry)
                ? new(new DateTimeOffset(ticks, TimeSpan.Zero), entry)
                : throw new RefusedException("credit.place-unknown", "This place in the account does not exist. Begin again.");
    }

    /// <summary>Writes it as one word.</summary>
    /// <returns>For example "638712345678901234_0b7a4a537c0e4b578a863f8f3b0f7a11".</returns>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{At.UtcTicks}_{EntryId:N}");
}
