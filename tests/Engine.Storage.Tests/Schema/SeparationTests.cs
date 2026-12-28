using Engine.Runtime.Items;
using Engine.Runtime.Settings;
using Engine.Storage.Tests.Documents;
using Npgsql;

namespace Engine.Storage.Tests.Schema;

public sealed class SeparationTests(PostgresServer server)
{
    [Fact]
    public async Task A_query_without_a_filter_sees_only_its_own_business()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Postgres, server);
        var other = Guid.NewGuid();
        await FillAsync(site, site.Business, sales: 1);
        await FillAsync(site, other, sales: 2);

        foreach (var table in await TablesAsync(site))
        {
            var count = $"SELECT COUNT(*) FROM {table}";
            var all = await site.Raw.ReadAsync<long>(count);
            var mine = await site.Raw.ReadAsAppAsync<long>(count, site.Business);
            var theirs = await site.Raw.ReadAsAppAsync<long>(count, other);

            Assert.True(mine > 0 && theirs > 0, $"{table} was not filled, so it was not tested.");
            Assert.True(mine + theirs == all, $"{table} shows rows of another business.");
            Assert.True(await site.Raw.ReadAsAppAsync<long>($"{count} WHERE business_id = '{other}'", site.Business) == 0, $"{table} can be asked for another business.");
            Assert.True(await site.Raw.ReadAsAppAsync<long>(count, null) == 0, $"{table} shows rows when no business was chosen.");
        }
    }

    [Fact]
    public async Task A_row_cannot_be_added_for_another_business()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Postgres, server);
        await FillAsync(site, site.Business, sales: 1);

        foreach (var table in await TablesAsync(site))
        {
            var copy = $"INSERT INTO {table} SELECT (json_populate_record(t, json_build_object('business_id', '{Guid.NewGuid()}'))).* FROM {table} t";
            var refusal = await Assert.ThrowsAsync<PostgresException>(() => site.Raw.ExecuteAsync(copy, site.Business));
            Assert.Contains("row-level security", refusal.MessageText, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task The_program_cannot_switch_the_separation_off()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Postgres, server);
        foreach (var sql in new[] { "ALTER TABLE documents DISABLE ROW LEVEL SECURITY", "DROP POLICY documents_one_business ON documents", "ALTER ROLE engine_app BYPASSRLS" })
            await Assert.ThrowsAsync<PostgresException>(() => site.Raw.ExecuteAsync(sql, site.Business));
    }

    /// <summary>Every table, except the list of structure steps, which holds no business data and is closed to the program.</summary>
    private static async Task<string[]> TablesAsync(TestSite site)
    {
        var tables = await site.Raw.ReadAsync<string>(
            "SELECT string_agg(tablename, ',' ORDER BY tablename) FROM pg_tables WHERE schemaname = 'public' AND tablename <> 'structure_steps'");
        return tables.Split(',');
    }

    private static async Task FillAsync(TestSite site, Guid business, int sales)
    {
        site.Use(new RecordSaleHandler(site.Time, new NoticeList()));
        for (var i = 1; i <= sales; i++)
        {
            await site.Engine.ExecuteAsync(new RecordSale(Guid.NewGuid()), site.Context() with { BusinessId = business, SiteId = business });
            await site.Engine.ExecuteAsync(new SaveItem(Sample.Item($"A{i}", "Sample")), site.Context() with { BusinessId = business, SiteId = business });
            await site.Engine.ExecuteAsync(new ApplySettings(Sample.Settings(site.Device, site.User)), site.Context() with { BusinessId = business, SiteId = business });
        }
    }
}
