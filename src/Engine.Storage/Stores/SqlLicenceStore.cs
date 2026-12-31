using Engine.Runtime.Licences;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

/// <summary>Keeps the licence of the computer in the database.</summary>
/// <param name="scope">The site.</param>
internal sealed class SqlLicenceStore(SqlScope scope) : ILicenceStore
{
    /// <inheritdoc/>
    public async Task<KeptLicence?> FindAsync(CancellationToken cancel) =>
        (await scope.Session.QueryAsync(
            "SELECT licence_text, seen_at FROM site_licence WHERE business_id = @business AND site_id = @site",
            r => new KeptLicence(r.GetString(0), SqlText.ToTime(r.GetString(1))), cancel, ("business", scope.BusinessId), ("site", scope.SiteId)).ConfigureAwait(false)).SingleOrDefault();

    /// <inheritdoc/>
    public Task SaveAsync(KeptLicence licence, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO site_licence (business_id, site_id, licence_text, seen_at) VALUES (@business, @site, @text, @seen)
        ON CONFLICT (business_id, site_id) DO UPDATE SET licence_text = excluded.licence_text, seen_at = excluded.seen_at
        """,
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("text", licence.Text), ("seen", SqlText.From(licence.SeenAt)));

    /// <inheritdoc/>
    public Task NoteTimeAsync(DateTimeOffset time, CancellationToken cancel) => scope.Session.ExecuteAsync(
        "UPDATE site_licence SET seen_at = @seen WHERE business_id = @business AND site_id = @site AND seen_at < @seen",
        cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("seen", SqlText.From(time)));
}
