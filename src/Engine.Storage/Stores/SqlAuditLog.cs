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
        SELECT sequence, business_id, site_id, node_id, written_at, user_id, device_id, command_id, action, subject_id, details_json,
          previous_fingerprint
        FROM audit_entries WHERE {OfThisNode} AND sequence > @after ORDER BY sequence LIMIT @limit
        """,
        Read, cancel, [.. Node, ("after", after), ("limit", (long)limit)]).ConfigureAwait(false);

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
