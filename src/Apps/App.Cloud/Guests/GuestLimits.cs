using System.Threading.RateLimiting;
using Engine.Contracts.Commands;

namespace App.Cloud.Guests;

/// <summary>
/// Slows down whoever asks too often. A phone can pretend to be many, so each spot has a limit too. Nothing is counted for an internet address:
/// all guests of a site share one.
/// </summary>
internal sealed class GuestLimits : IDisposable
{
    private readonly PartitionedRateLimiter<(GuestAction Action, string Phone)> _phones = PartitionedRateLimiter.Create<(GuestAction Action, string Phone), (GuestAction, string)>(
        p => RateLimitPartition.GetFixedWindowLimiter(p, _ => InMinute(PerPhone(p.Action))));

    private readonly PartitionedRateLimiter<(GuestAction Action, Guid Spot)> _spots = PartitionedRateLimiter.Create<(GuestAction Action, Guid Spot), (GuestAction, Guid)>(
        s => RateLimitPartition.GetFixedWindowLimiter(s, _ => InMinute(PerSpot(s.Action))));

    /// <summary>How often one phone can do something in a minute.</summary>
    public static int PerPhone(GuestAction action) => action switch
    {
        GuestAction.Look => 12,
        GuestAction.Follow or GuestAction.Price => 40,
        _ => 6,
    };

    /// <summary>The same for all phones at one spot. A large family fits into it.</summary>
    public static int PerSpot(GuestAction action) => action switch
    {
        GuestAction.Look => 120,
        GuestAction.Follow or GuestAction.Price => 600,
        _ => 20,
    };

    /// <summary>Refuses what is too much.</summary>
    /// <exception cref="CommandRefusedException">The phone or its spot has to wait.</exception>
    public void Require(GuestAction action, string phone, Guid spot)
    {
        // The phone first. Then one that asks too often takes nothing from the others at the same table.
        using var forPhone = _phones.AttemptAcquire((action, phone));
        if (forPhone.IsAcquired)
        {
            using var forSpot = _spots.AttemptAcquire((action, spot));
            if (forSpot.IsAcquired) return;
        }

        throw new CommandRefusedException("request.too-many", "Too many requests. Wait a minute.");
    }

    public void Dispose()
    {
        _phones.Dispose();
        _spots.Dispose();
    }

    private static FixedWindowRateLimiterOptions InMinute(int most) => new() { PermitLimit = most, Window = TimeSpan.FromMinutes(1) };
}
