namespace Engine.Core.Licences;

/// <summary>What was agreed about the licence of one site. Only the online service knows it.</summary>
/// <param name="PaidUntil">The last day that was paid, or null before the site sells for real. The free days begin then.</param>
/// <param name="IsStopped">Whether support stopped renewing it.</param>
public sealed record LicenceTerms(DateOnly? PaidUntil, bool IsStopped)
{
    /// <summary>How many days nobody pays for at the beginning.</summary>
    public const int FreeDays = 30;

    /// <summary>How many days a licence is valid without another renewal. So a month without internet stops nobody.</summary>
    public const int LongestDays = 35;

    /// <summary>How many days are left after the last paid day.</summary>
    public const int DaysAfterPaid = 7;

    /// <summary>Until when a licence of this moment is valid.</summary>
    /// <param name="now">The time.</param>
    /// <returns>The first moment without a licence. It is not after <paramref name="now"/> if there is none any more.</returns>
    public DateTimeOffset FindEnd(DateTimeOffset now)
    {
        var longest = now + TimeSpan.FromDays(LongestDays);
        if (PaidUntil is not { } paid) return longest;
        var end = new DateTimeOffset(paid.AddDays(DaysAfterPaid + 1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        return end < longest ? end : longest;
    }
}
