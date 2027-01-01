using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Online;
using Engine.Runtime.Security;
using Engine.Storage.Backups;
using Engine.Storage.Sql;

namespace Engine.Storage.Sync;

/// <summary>Keeps the recovery keys of the sites, so that a backup file can be opened when the computer that made it is gone.</summary>
/// <param name="database">The database of the cloud.</param>
/// <param name="box">Encrypts them. Its key is not in the database.</param>
/// <param name="time">The clock.</param>
public sealed class CloudRecoveryKeys(PostgresDatabase database, SecretBox box, TimeProvider time)
{
    /// <summary>A computer has one. Each replacement and each new installation brings another one, so this is never reached by honest use.</summary>
    private const int Most = 50;

    private const string OfThisSite = "business_id = @business AND site_id = @site";

    /// <summary>Keeps the key of a site, unless it is known already.</summary>
    /// <param name="sender">Which site it is, with its key for the cloud.</param>
    /// <param name="text">The recovery key as people write it.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is kept.</returns>
    /// <exception cref="RefusedException">It is no such key, or the site is not known.</exception>
    public async Task KeepAsync(SyncIdentity sender, string text, CancellationToken cancel)
    {
        var key = RecoveryKey.Read(text) ?? throw new RefusedException("request.invalid", "This is no recovery key.");
        (string, object?)[] site = [("business", sender.BusinessId), ("site", sender.SiteId), ("hash", LongSecret.Hash(key.Text))];
        await database.WriteAsync(
            sender.BusinessId, sender.SiteId,
            async session =>
            {
                await CloudInbox.ReadSenderAsync(session, sender, cancel).ConfigureAwait(false);
                return await session.ExecuteAsync(
                    $"""
                    INSERT INTO site_recovery_keys (business_id, site_id, key_hash, sealed_key, received_at)
                    SELECT @business, @site, @hash, @sealed, @now WHERE (SELECT COUNT(*) FROM site_recovery_keys WHERE {OfThisSite}) < {Most}
                    ON CONFLICT (business_id, site_id, key_hash) DO NOTHING
                    """,
                    cancel, [.. site, ("sealed", box.Seal(key.Text, sender.SiteId)), ("now", SqlText.From(time.GetUtcNow()))]).ConfigureAwait(false);
            },
            cancel).ConfigureAwait(false);
    }

    /// <summary>Reads the keys of a site.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The keys with the time since when each is known, the newest first.</returns>
    public Task<IReadOnlyList<(SecretText Key, DateTimeOffset Since)>> ReadAsync(Guid businessId, Guid siteId, CancellationToken cancel) => database.ReadAsync(
        businessId, siteId,
        async session => (IReadOnlyList<(SecretText, DateTimeOffset)>)await session.QueryAsync(
            $"SELECT sealed_key, received_at FROM site_recovery_keys WHERE {OfThisSite} ORDER BY received_at DESC, key_hash",
            r => (box.Open(r.GetString(0), siteId), SqlText.ToTime(r.GetString(1))), cancel, ("business", businessId), ("site", siteId)).ConfigureAwait(false),
        cancel);
}
