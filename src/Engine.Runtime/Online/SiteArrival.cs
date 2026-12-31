using Engine.Core.Closing;

namespace Engine.Runtime.Online;

/// <summary>What the cloud has of one site.</summary>
/// <param name="SiteId">The site.</param>
/// <param name="LastHeardAt">When it last reached the cloud.</param>
/// <param name="HasSentAll">Whether it had nothing more to send then.</param>
/// <param name="HasDifferences">Whether the last comparison found any.</param>
/// <param name="LastClosed">The last closed day.</param>
/// <param name="LastSale">The last day with a sale.</param>
public sealed record SiteArrival(Guid SiteId, DateTimeOffset? LastHeardAt, bool HasSentAll, bool HasDifferences, DateOnly? LastClosed, DateOnly? LastSale)
{
    // A connected site says something every minute. This leaves room for a slow line.
    private static readonly TimeSpan Quiet = TimeSpan.FromMinutes(10);

    /// <summary>Until when the figures of the site say everything. A connected one that sent all of it is as good as now.</summary>
    /// <param name="now">The time.</param>
    /// <returns>The time, or null if it never sent anything.</returns>
    public DateTimeOffset? UntilWhen(DateTimeOffset now) => LastHeardAt is { } heard && heard < now - Quiet ? heard : LastHeardAt is null ? null : now;

    /// <summary>Decides whether a day is final. A site sends its records in order and the closing last, so nothing of the day can follow it.</summary>
    /// <param name="date">The day.</param>
    /// <param name="day">When days start at the site.</param>
    /// <param name="hasRecords">Whether anything of that day is here.</param>
    /// <param name="now">The time.</param>
    /// <returns>The state.</returns>
    public NightState Judge(DateOnly date, BusinessDay day, bool hasRecords, DateTimeOffset now)
    {
        if (LastHeardAt is not { } heard) return NightState.NeverSent;
        if (HasDifferences) return NightState.Differences;
        if (LastClosed >= date) return NightState.Complete;

        var end = day.EndOf(date);
        if (heard < (now < end ? now - Quiet : end)) return NightState.Silent;
        if (!HasSentAll) return NightState.Sending;
        if (now < end) return NightState.DayOpen;
        return hasRecords ? NightState.NotClosed : NightState.Complete;
    }
}
