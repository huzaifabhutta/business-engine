using System.Net;
using System.Security.Cryptography.X509Certificates;

namespace App.Site.Sharing.Encryption;

/// <summary>
/// What the main computer shows to the tablets at one address. Each new connection asks for it, so it is renewed in time without a clock
/// that could fail. Tablets trust the authority behind it, and notice nothing.
/// </summary>
/// <param name="authority">Signs it.</param>
/// <param name="address">The address that tablets open.</param>
/// <param name="time">The clock.</param>
internal sealed class SiteCertificate(SiteAuthority authority, IPAddress address, TimeProvider time)
{
    /// <summary>A computer that was off for months still has time to renew it.</summary>
    private static readonly TimeSpan BeforeEnd = TimeSpan.FromDays(120);

    private readonly Lock _turn = new();
    private X509Certificate2? _current;

    /// <summary>One that is valid now.</summary>
    public X509Certificate2 Get()
    {
        lock (_turn)
        {
            // The clock can also have been wrong before. The old one is not disposed, because a connection may just be using it.
            var now = time.GetUtcNow();
            if (_current is null || _current.NotAfter - BeforeEnd < now || _current.NotBefore > now) _current = authority.Issue([address], now);
            return _current;
        }
    }
}
