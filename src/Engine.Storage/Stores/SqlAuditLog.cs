using System.Data.Common;
using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Runtime.Audit;
using Engine.Runtime.Json;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlAuditLog(SqlScope scope) : IAuditLog
{
    private const string OfThisNode = "business_id = @business AND site_id = @site AND node_id = @node";

    private const string Columns =
        "sequence, business_id, site_id, node_id, written_at, user_id, device_id, command_id, action, subject_id, details_json, previous_fingerprint";

    public int AddedCount { get; private set; }

    public async Task AddAsync(CommandContext context, string action, Guid? subjectId, object details, CancellationToken cancel)
    {
        var (last, fingerprint) = await ReadEndAsync(cancel).ConfigureAwait(false);
        var entry = new AuditEntry
        {
            Sequence = last + 1,
            BusinessId = scope.BusinessId,
            SiteId = scope.SiteId,
            NodeId = scope.NodeId,
            At = scope.Time.GetUtcNow(),
            UserId = context.UserId,
            DeviceId = context.DeviceId,
            CommandId = context.CommandId,
            Action = action,
            SubjectId = subjectId,
            DetailsJson = JsonSerializer.Serialize(details, EngineJson.Options),
            PreviousFingerprint = fingerprint,
        };

        await scope.Session.ExecuteAsync(
            """
            INSERT INTO audit_entries (business_id, site_id, node_id, sequence, written_at, user_id, device_id, command_id, action, subject_id,
              details_json, previous_fingerprint)
            VALUES (@business, @site, @node, @sequence, @at, @user, @device, @command, @action, @subject, @details, @previous)
            """,
            cancel, [.. Node, ("sequence", entry.Sequence), ("at", SqlText.From(entry.At)), ("user", entry.UserId), ("device", entry.DeviceId),
            ("command", entry.CommandId), ("action", action), ("subject", subjectId), ("details", entry.DetailsJson), ("previous", fingerprint)])
            .ConfigureAwait(false);
        await scope.Session.ExecuteAsync(
            """
            INSERT INTO audit_ends (business_id, site_id, node_id, sequence, fingerprint) VALUES (@business, @site, @node, @sequence, @fingerprint)
            ON CONFLICT (business_id, site_id, node_id) DO UPDATE SET sequence = excluded.sequence, fingerprint = excluded.fingerprint
            """,
            cancel, [.. Node, ("sequence", entry.Sequence), ("fingerprint", entry.CalculateFingerprint())]).ConfigureAwait(false);
        AddedCount++;
    }

    public async Task<IReadOnlyList<AuditEntry>> ReadAsync(long after, int limit, CancellationToken cancel) => await scope.Session.QueryAsync(
        $"""
        SELECT {Columns} FROM audit_entries WHERE {OfThisNode} AND sequence > @after ORDER BY sequence LIMIT @limit
        """,
        Read, cancel, [.. Node, ("after", after), ("limit", (long)limit)]).ConfigureAwait(false);

    public async Task<IReadOnlyList<AuditEntry>> SearchAsync(AuditSearch search, int limit, CancellationToken cancel)
    {
        var values = new List<(string, object?)>
        {
            ("business", scope.BusinessId), ("site", scope.SiteId), ("from", SqlText.From(search.From)), ("until", SqlText.From(search.Until)), ("limit", (long)limit),
        };
        var conditions = "business_id = @business AND site_id = @site AND written_at >= @from AND written_at < @until";
        if (search.UserId is { } user)
        {
            conditions += " AND user_id = @user";
            values.Add(("user", user));
        }

        if (search.Actions.Count > 0) conditions += $" AND action IN ({List("action", search.Actions)})";
        if (search.Hidden.Count > 0) conditions += $" AND action NOT IN ({List("hidden", search.Hidden)})";
        if (search.Before is { } before)
        {
            conditions += " AND (written_at, node_id, sequence) < (@beforeAt, @beforeNode, @beforeSequence)";
            values.AddRange([("beforeAt", SqlText.From(before.At)), ("beforeNode", before.NodeId), ("beforeSequence", before.Sequence)]);
        }

        return await scope.Session.QueryAsync(
            $"SELECT {Columns} FROM audit_entries WHERE {conditions} ORDER BY written_at DESC, node_id DESC, sequence DESC LIMIT @limit",
            Read, cancel, [.. values]).ConfigureAwait(false);

        // Only the numbered parameter names are put into the text. The actions themselves are parameters.
        string List(string name, IReadOnlyList<string> actions)
        {
            values.AddRange(actions.Select((a, i) => ($"{name}{i}", (object?)a)));
            return string.Join(", ", actions.Select((_, i) => $"@{name}{i}"));
        }
    }

    public async Task<(long Sequence, string Fingerprint)> ReadEndAsync(CancellationToken cancel)
    {
        var end = await scope.Session.QueryAsync(
            $"SELECT sequence, fingerprint FROM audit_ends WHERE {OfThisNode}",
            r => (r.GetInt64(0), r.GetString(1)), cancel, Node).ConfigureAwait(false);
        return end.Count == 0 ? (0, AuditEntry.Start) : end[0];
    }

    private (string Name, object? Value)[] Node => [("business", scope.BusinessId), ("site", scope.SiteId), ("node", scope.NodeId)];

    private static AuditEntry Read(DbDataReader r) => new()
    {
        Sequence = r.GetInt64(0),
        BusinessId = r.GetGuid(1),
        SiteId = r.GetGuid(2),
        NodeId = r.GetGuid(3),
        At = SqlText.ToTime(r.GetString(4)),
        UserId = r.GetGuid(5),
        DeviceId = r.GetGuid(6),
        CommandId = r.GetGuid(7),
        Action = r.GetString(8),
        SubjectId = r.GetGuidOrNull(9),
        DetailsJson = r.GetString(10),
        PreviousFingerprint = r.GetString(11),
    };
}
