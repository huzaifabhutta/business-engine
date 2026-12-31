using System.Threading.RateLimiting;
using Engine.Contracts.Commands;
using Microsoft.AspNetCore.Http;

namespace App.Web;

/// <summary>What nobody needs often, such as registering a business. Many phones share one address in mobile networks, so it is never only one.</summary>
public sealed class HourlyLimit : IDisposable
{
    private readonly PartitionedRateLimiter<(string Address, string Name, int Most)> _limiter = PartitionedRateLimiter.Create<(string Address, string Name, int Most), (string, string)>(
        a => RateLimitPartition.GetFixedWindowLimiter((a.Address, a.Name), _ => new FixedWindowRateLimiterOptions { PermitLimit = a.Most, Window = TimeSpan.FromHours(1) }));

    /// <summary>Counts one attempt.</summary>
    /// <param name="http">The request.</param>
    /// <param name="name">What it is about.</param>
    /// <param name="most">How many are allowed from one address in an hour.</param>
    /// <exception cref="CommandRefusedException">When there were too many.</exception>
    public void Require(HttpContext http, string name, int most)
    {
        ArgumentNullException.ThrowIfNull(http);
        using var permit = _limiter.AttemptAcquire(($"{http.Connection.RemoteIpAddress}", name, most));
        if (!permit.IsAcquired) throw new CommandRefusedException("request.too-often", "Too many attempts. Try again in one hour.");
    }

    /// <inheritdoc/>
    public void Dispose() => _limiter.Dispose();
}
