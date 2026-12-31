using System.Security.Cryptography;
using Engine.Contracts.Security;
using Engine.Core.Licences;
using Engine.Core.Refusals;
using Engine.Runtime.Licences;
using Engine.Storage.Sql;

namespace Engine.Storage.Sync;

/// <summary>Signs the licences of all sites. It is a part of the online service only.</summary>
/// <param name="database">The database of the cloud.</param>
/// <param name="privateKey">Signs them, or null if this service gives none.</param>
/// <param name="time">The clock.</param>
public sealed class CloudLicences(PostgresDatabase database, SecretText? privateKey, TimeProvider time)
{
    private const string OfThisSite = "business_id = @business AND site_id = @site";
    private const int LongestKey = 200;

    /// <summary>Gives the computer of a site a licence. The first one that asks is its computer, until support replaces it.</summary>
    /// <param name="sender">Which site asks, with its key.</param>
    /// <param name="computerKey">The public key of its computer.</param>
    /// <param name="cancel">Cancels the work.</param>
    /// <returns>The signed licence.</returns>
    /// <exception cref="RefusedException">It is another computer, or the licence was stopped or not paid.</exception>
    public async Task<string> RenewAsync(SyncIdentity sender, string computerKey, CancellationToken cancel)
    {
        if (privateKey is null) throw new RefusedException("licence.not-used", "This service gives no licences.");
        if (!IsKey(computerKey)) throw new RefusedException("request.invalid", "The question must name the key of the computer.");
        var licence = await database.WriteAsync(sender.BusinessId, sender.SiteId, session => IssueAsync(session, sender, computerKey, cancel), cancel).ConfigureAwait(false);
        using var key = LicenceKey.Read(privateKey.Reveal());
        return key.Sign(licence);
    }

    /// <summary>Another computer may ask next, because support gave the site a new key.</summary>
    internal static Task ForgetComputerAsync(SqlSession session, Guid businessId, Guid siteId, CancellationToken cancel) => session.ExecuteAsync(
        $"UPDATE issued_licences SET computer_key = NULL WHERE {OfThisSite}", cancel, ("business", businessId), ("site", siteId));

    private async Task<Licence> IssueAsync(SqlSession session, SyncIdentity sender, string computerKey, CancellationToken cancel)
    {
        var (_, known) = await CloudInbox.ReadSenderAsync(session, sender, cancel).ConfigureAwait(false);
        (string, object?)[] site = [("business", sender.BusinessId), ("site", sender.SiteId)];
        var (terms, number, computer) = (await session.QueryAsync(
            """
            INSERT INTO issued_licences (business_id, site_id, is_stopped, last_number) VALUES (@business, @site, 0, 1)
            ON CONFLICT (business_id, site_id) DO UPDATE SET last_number = issued_licences.last_number + 1
            RETURNING paid_until, is_stopped, last_number, computer_key
            """,
            r => (new LicenceTerms(r.GetStringOrNull(0) is { } paid ? SqlText.ToDate(paid) : null, r.GetFlag(1)), r.GetInt64(2), r.GetStringOrNull(3)),
            cancel, site).ConfigureAwait(false)).Single();
        if (terms.IsStopped) throw new RefusedException("licence.stopped", "The licence of this site is no longer renewed.");
        if (computer is not null && computer != computerKey) throw new RefusedException("licence.other-computer", "This licence is for another computer.");

        // A site that is still testing has sent nothing. Its free days begin with the real sales.
        var now = time.GetUtcNow();
        if (terms.PaidUntil is null && known.LastNumber > 0) terms = terms with { PaidUntil = DateOnly.FromDateTime(now.UtcDateTime).AddDays(LicenceTerms.FreeDays) };
        var end = terms.FindEnd(now);
        if (end <= now) throw new RefusedException("licence.unpaid", "The licence of this site was not paid.");
        await session.ExecuteAsync(
            $"UPDATE issued_licences SET paid_until = @paid, computer_key = @computer, issued_at = @now, valid_until = @end WHERE {OfThisSite}", cancel,
            [.. site, ("paid", terms.PaidUntil is { } until ? SqlText.From(until) : null), ("computer", computerKey), ("now", SqlText.From(now)), ("end", SqlText.From(end))])
            .ConfigureAwait(false);
        return new Licence(sender.BusinessId, sender.SiteId, computerKey, number, now, end);
    }

    private static bool IsKey(string text)
    {
        if (text.Length > LongestKey) return false;
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(text), out _);
            return true;
        }
        catch (Exception problem) when (problem is FormatException or CryptographicException)
        {
            return false;
        }
    }
}
