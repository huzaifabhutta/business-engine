using System.Security.Cryptography;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlCounterStore(SqlScope scope) : ICounterStore
{
    // Without letters and digits that look alike, because people read these numbers to each other.
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int CodeLength = 5;

    public async Task<long> NextAsync(string name, CancellationToken cancel)
    {
        var next = await scope.Session.QueryAsync(
            """
            INSERT INTO counters (business_id, site_id, name, value) VALUES (@business, @site, @name, 1)
            ON CONFLICT (business_id, site_id, name) DO UPDATE SET value = counters.value + 1
            RETURNING value
            """,
            r => r.GetInt64(0), cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("name", name)).ConfigureAwait(false);
        return next.Single();
    }

    public async Task<string> ReadNodeCodeAsync(CancellationToken cancel)
    {
        var known = await scope.Session.QueryAsync(
            "SELECT number_code FROM site_nodes WHERE business_id = @business AND site_id = @site AND node_id = @node", r => r.GetString(0), cancel, Node)
            .ConfigureAwait(false);
        if (known.Count > 0) return known[0];

        var code = await HasOtherNodesAsync(cancel).ConfigureAwait(false) ? CreateCode(scope.NodeId) : string.Empty;
        await scope.Session.ExecuteAsync(
            "INSERT INTO site_nodes (business_id, site_id, node_id, number_code, started_at) VALUES (@business, @site, @node, @code, @at)",
            cancel, [.. Node, ("code", code), ("at", SqlText.From(scope.Time.GetUtcNow()))]).ConfigureAwait(false);
        return code;
    }

    /// <summary>
    /// Makes a code from the ID of the computer, which nobody else has. Two of a site are the same once in 24 million cases, and if the earlier
    /// one is known here, the database refuses the second.
    /// </summary>
    internal static string CreateCode(Guid nodeId) =>
        string.Concat(SHA256.HashData(nodeId.ToByteArray()).Take(CodeLength).Select(b => Alphabet[b % Alphabet.Length]));

    // Every computer writes into the audit log before it sells anything. Two short searches, because one with <> would read the whole log.
    private async Task<bool> HasOtherNodesAsync(CancellationToken cancel) => (await scope.Session.QueryAsync(
        """
        SELECT 1 WHERE EXISTS (SELECT 1 FROM site_nodes WHERE business_id = @business AND site_id = @site)
          OR EXISTS (SELECT 1 FROM audit_entries WHERE business_id = @business AND site_id = @site AND node_id < @node)
          OR EXISTS (SELECT 1 FROM audit_entries WHERE business_id = @business AND site_id = @site AND node_id > @node)
        """,
        _ => true, cancel, Node).ConfigureAwait(false)).Count > 0;

    private (string Name, object? Value)[] Node => [("business", scope.BusinessId), ("site", scope.SiteId), ("node", scope.NodeId)];
}
