using Engine.Storage.Sql;

namespace Engine.Storage.Sync;

/// <summary>A table of the cloud as it really is. Everything that a site sends is checked against it before it becomes part of any SQL.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Columns">All columns.</param>
/// <param name="Numbers">The columns that hold numbers.</param>
/// <param name="Ids">The columns that hold IDs. The two databases write them differently.</param>
/// <param name="Keys">The columns that make a row unique.</param>
/// <param name="IsOpen">Whether its rows may change. Finished records can only be added.</param>
/// <param name="IsRemovable">Whether its rows may disappear. The tax number of a sale may change, but not disappear.</param>
internal sealed record CloudTable(
    string Name, IReadOnlySet<string> Columns, IReadOnlyList<string> Numbers, IReadOnlyList<string> Ids, IReadOnlyList<string> Keys, bool IsOpen, bool IsRemovable)
{
    /// <summary>Reads the tables that sites may send.</summary>
    public static async Task<IReadOnlyDictionary<string, CloudTable>> ReadAsync(SqlSession session, IReadOnlyList<string> names, CancellationToken cancel)
    {
        var columns = await session.QueryAsync(
            """
            SELECT a.attrelid::regclass::text, a.attname::text, COALESCE(a.attnum = ANY (i.indkey), false), has_table_privilege(a.attrelid, 'UPDATE'),
              a.atttypid = 'int8'::regtype, a.atttypid = 'uuid'::regtype, has_table_privilege(a.attrelid, 'DELETE')
            FROM pg_attribute a LEFT JOIN pg_index i ON i.indrelid = a.attrelid AND i.indisprimary
            WHERE a.attrelid = ANY (SELECT to_regclass(n) FROM unnest(string_to_array(@names, ',')) n) AND a.attnum > 0 AND NOT a.attisdropped
            ORDER BY a.attnum
            """,
            r => (Table: r.GetString(0), Column: r.GetString(1), IsKey: r.GetBoolean(2), IsOpen: r.GetBoolean(3), IsNumber: r.GetBoolean(4), IsId: r.GetBoolean(5),
                IsRemovable: r.GetBoolean(6)),
            cancel, ("names", string.Join(',', names))).ConfigureAwait(false);
        return columns.GroupBy(c => c.Table).ToDictionary(
            t => t.Key,
            t => new CloudTable(
                t.Key, t.Select(c => c.Column).ToHashSet(), [.. t.Where(c => c.IsNumber).Select(c => c.Column)],
                [.. t.Where(c => c.IsId).Select(c => c.Column)], [.. t.Where(c => c.IsKey).Select(c => c.Column)],
                t.First().IsOpen, t.First().IsRemovable));
    }

    /// <summary>SQL that saves rows, given as one JSON text. A finished record that is already there stays as it is.</summary>
    public string Save(IReadOnlyList<string> columns)
    {
        var insert = $"INSERT INTO {Name} ({string.Join(", ", columns)}) SELECT {string.Join(", ", columns.Select(c => $"r.{c}"))} FROM {Rows}";

        // One question for each row. As one question for all, PostgreSQL would read everything that the business has.
        if (!IsOpen) return $"{insert} WHERE (SELECT 1 FROM {Name} t WHERE {SameKey}) IS NULL";
        var changing = columns.Except(Keys).Select(c => $"{c} = excluded.{c}").ToArray();
        return $"{insert} ON CONFLICT ({string.Join(", ", Keys)}) DO {(changing.Length == 0 ? "NOTHING" : $"UPDATE SET {string.Join(", ", changing)}")}";
    }

    /// <summary>SQL that removes rows, given as one JSON text.</summary>
    public string Remove => $"DELETE FROM {Name} t USING {Rows} WHERE {SameKey}";

    /// <summary>
    /// SQL that reads what one site has, as JSON and with IDs as SQLite writes them. A table that says nothing about sites, such as the items,
    /// belongs to the whole business. What the cloud recorded itself stays there.
    /// </summary>
    /// <param name="isFirst">Whether to begin with the first row, or after the one with the keys @key0, @key1 and so on.</param>
    public string Select(bool isFirst)
    {
        var isPart = !Columns.Contains("site_id") && Columns.Contains("document_id");
        var site = isPart ? "d.site_id = @site AND d.business_id = @business" : Columns.Contains("site_id") ? "t.site_id = @site" : "@site = @site";
        var after = isFirst ? string.Empty : $"WHERE ({string.Join(", ", Keys.Select(Order))}) > ({string.Join(", ", Keys.Select((k, i) => $"@key{i}::text{Type(k)}"))})";

        // First everything of the site, and then the part. As one question, PostgreSQL may walk through the records of all businesses in the order of
        // the keys, which takes longer than anyone waits.
        return $"""
            WITH mine AS MATERIALIZED (
              SELECT t.* FROM {(isPart ? $"documents d JOIN {Name} t ON t.document_id = d.document_id" : $"{Name} t")}
              WHERE t.business_id = @business AND {site} AND {(Columns.Contains("node_id") ? "t.node_id <> @cloud" : "@cloud = @cloud")})
            SELECT row_to_json(r)::text FROM (
              SELECT {string.Join(", ", Columns.Select(c => Ids.Contains(c) ? $"upper(t.{c}::text) AS {c}" : $"t.{c}"))}
              FROM mine t {after} ORDER BY {string.Join(", ", Keys.Select(Order))} LIMIT @limit) r
            """;
    }

    private string Order(string key) => Ids.Contains(key) || Numbers.Contains(key) ? $"t.{key}" : $"t.{key} COLLATE \"C\"";

    private string Type(string key) => Ids.Contains(key) ? "::uuid" : Numbers.Contains(key) ? "::int8" : string.Empty;

    private string Rows => $"json_populate_recordset(NULL::{Name}, @rows::json) r";

    private string SameKey => string.Join(" AND ", Keys.Select(k => $"t.{k} = r.{k}"));
}
