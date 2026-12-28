using System.Text.Json;
using Engine.Core.Refusals;

namespace Engine.Storage.Sync;

/// <summary>Rows that follow each other and can be saved with one statement.</summary>
internal sealed class RowGroup
{
    private readonly List<string> _rows = [];
    private readonly HashSet<string> _keys = [];

    private RowGroup(CloudTable table, bool isRemoved, IReadOnlyList<string> columns) => (Table, IsRemoved, Columns) = (table, isRemoved, columns);

    public CloudTable Table { get; }

    public bool IsRemoved { get; }

    public IReadOnlyList<string> Columns { get; }

    public string RowsJson => $"[{string.Join(',', _rows)}]";

    /// <summary>Checks all entries, and joins neighbours. The order never changes.</summary>
    public static IReadOnlyList<RowGroup> Create(IEnumerable<SyncEntry> entries, IReadOnlyDictionary<string, CloudTable> tables, SyncIdentity sender)
    {
        var groups = new List<RowGroup>();
        foreach (var entry in entries)
        {
            if (!tables.TryGetValue(entry.Table, out var table)) throw TooOld(entry.Table);
            if (entry.IsRemoved && !table.IsRemovable) throw new RefusedException("sync.finished-record", "A finished record cannot be removed.");
            using var row = JsonDocument.Parse(entry.RowJson);
            var columns = row.RootElement.EnumerateObject().Select(p => p.Name).ToArray();
            if (columns.FirstOrDefault(c => !table.Columns.Contains(c)) is { } unknown) throw TooOld($"{entry.Table}.{unknown}");
            if (!Belongs(row.RootElement, "business_id", sender.BusinessId) || (table.Columns.Contains("site_id") && !Belongs(row.RootElement, "site_id", sender.SiteId)))
                throw new RefusedException("sync.other-site", "These records belong to another site.");

            var key = string.Join('|', table.Keys.Select(k => row.RootElement.TryGetProperty(k, out var value) ? value.ToString().ToUpperInvariant() : string.Empty));
            var last = groups.Count > 0 ? groups[^1] : null;
            if (last is null || last.Table != table || last.IsRemoved != entry.IsRemoved || !last.Columns.SequenceEqual(columns) || last._keys.Contains(key))
                groups.Add(last = new RowGroup(table, entry.IsRemoved, columns));
            last._rows.Add(entry.RowJson);
            last._keys.Add(key);
        }

        return groups;
    }

    private static bool Belongs(JsonElement row, string column, Guid expected) =>
        row.TryGetProperty(column, out var value) && value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out var id) && id == expected;

    private static RefusedException TooOld(string what) =>
        new("sync.cloud-too-old", $"The cloud does not know '{what}' yet. It must be updated before the sites.");
}
