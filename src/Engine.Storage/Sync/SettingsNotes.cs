using System.Data.Common;
using Engine.Storage.Sql;

namespace Engine.Storage.Sync;

/// <summary>Lets PostgreSQL itself note every changed setting with a version, so that no command can forget it.</summary>
internal static class SettingsNotes
{
    /// <summary>Is "on" while the records of a site are saved.</summary>
    public const string ReceivingSetting = "engine.is_receiving";

    // The version is also at least the time, so it stays ahead of every site after a backup was put back.
    // Changing the row of the business makes a second change wait for the first, so versions become visible in their order.
    private const string Functions =
        $"""
        CREATE OR REPLACE FUNCTION note_settings_row(name text, keys text, ids text, content jsonb, removed boolean) RETURNS boolean LANGUAGE plpgsql AS $$
        DECLARE next bigint; c text; business uuid := (content->>'business_id')::uuid;
        BEGIN
          UPDATE settings_versions SET version = GREATEST(version + 1, (extract(epoch FROM clock_timestamp()) * 1000)::bigint)
            WHERE business_id = business RETURNING version INTO next;
          IF NOT FOUND THEN RETURN false; END IF;
          FOREACH c IN ARRAY string_to_array(ids, ',') LOOP
            IF content->>c IS NOT NULL THEN content := jsonb_set(content, ARRAY[c], to_jsonb(upper(content->>c))); END IF;
          END LOOP;
          INSERT INTO settings_changes (business_id, table_name, row_key, site_id, version, is_removed, row_json)
            SELECT business, name, string_agg(content->>k, ' ' ORDER BY i), (content->>'site_id')::uuid, next, CASE WHEN removed THEN 1 ELSE 0 END, content::text
            FROM unnest(string_to_array(keys, ',')) WITH ORDINALITY AS u(k, i)
          ON CONFLICT (business_id, table_name, row_key) DO UPDATE SET version = excluded.version, is_removed = excluded.is_removed, row_json = excluded.row_json;
          RETURN true;
        END $$;

        CREATE OR REPLACE FUNCTION note_settings() RETURNS trigger LANGUAGE plpgsql AS $$
        DECLARE content jsonb;
        BEGIN
          IF TG_OP = 'DELETE' THEN content := to_jsonb(OLD); ELSE content := to_jsonb(NEW); END IF;
          IF NOT note_settings_row(TG_TABLE_NAME, TG_ARGV[0], TG_ARGV[1], content, TG_OP = 'DELETE')
            AND current_setting('{ReceivingSetting}', true) IS DISTINCT FROM 'on'
            AND EXISTS (SELECT 1 FROM sync_sites WHERE business_id = (content->>'business_id')::uuid)
            THEN RAISE EXCEPTION '{SettingsRefusal.AtSite}';
          END IF;
          RETURN NULL;
        END $$;
        """;

    /// <summary>Adds the notes to the tables, or renews them.</summary>
    /// <param name="connection">An open connection of the owner of the tables.</param>
    /// <param name="tables">The tables with settings.</param>
    /// <param name="cancel">Stops between tables.</param>
    public static async Task UpdateAsync(DbConnection connection, IReadOnlyList<string> tables, CancellationToken cancel)
    {
        var transaction = await connection.BeginTransactionAsync(cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var session = new SqlSession(connection, transaction);
            await session.ExecuteAsync(Functions, cancel).ConfigureAwait(false);
            foreach (var table in (await CloudTable.ReadAsync(session, tables, cancel).ConfigureAwait(false)).Values)
            {
                await session.ExecuteAsync(
                    $"""
                    CREATE OR REPLACE TRIGGER {table.Name}_note_settings AFTER INSERT OR UPDATE OR DELETE ON {table.Name}
                    FOR EACH ROW EXECUTE FUNCTION note_settings('{string.Join(',', table.Keys)}', '{string.Join(',', table.Ids)}')
                    """,
                    cancel).ConfigureAwait(false);
            }

            await transaction.CommitAsync(cancel).ConfigureAwait(false);
        }
    }

    /// <summary>SQL that notes every row that one business has in a table now.</summary>
    public static string NoteAll(CloudTable table) =>
        $"""
        SELECT COUNT(note_settings_row('{table.Name}', '{string.Join(',', table.Keys)}', '{string.Join(',', table.Ids)}', to_jsonb(t), false))
        FROM {table.Name} t WHERE business_id = @business
        """;
}
