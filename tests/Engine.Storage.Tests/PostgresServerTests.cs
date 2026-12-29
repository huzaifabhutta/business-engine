using Engine.Runtime.Items;
using Npgsql;

namespace Engine.Storage.Tests;

/// <summary>Tests share databases one after the other. None of them may notice that.</summary>
public sealed class PostgresServerTests(PostgresServer server)
{
    [Fact]
    public async Task A_database_that_a_test_filled_is_empty_for_the_next_one()
    {
        var site = await TestSite.CreateAsync(DatabaseKind.Postgres, server);
        await site.SetUpAsync();
        await site.SendAsync(new SaveItem(Sample.Item("1", "Tea", 100)));
        var name = NameOf(site.Raw);
        var steps = await site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM structure_steps");
        await site.DisposeAsync();

        var others = new List<RawDatabase>();
        try
        {
            while (others.All(o => NameOf(o) != name))
            {
                Assert.True(others.Count < 50, "The database was not given out again.");
                others.Add(await RawDatabase.CreateAsync(DatabaseKind.Postgres, server));
            }

            var again = others[^1];
            Assert.Equal(steps, await again.ReadAsync<int>("SELECT COUNT(*) FROM structure_steps"));
            var tables = (await again.ReadAsync<string>("SELECT string_agg(tablename, ',') FROM pg_tables WHERE schemaname = 'public' AND tablename <> 'structure_steps'")).Split(',');
            Assert.True(tables.Length > 20);
            foreach (var table in tables) Assert.Equal(0, await again.ReadAsync<int>($"SELECT COUNT(*) FROM {table}"));
        }
        finally
        {
            foreach (var other in others) await other.DisposeAsync();
        }
    }

    [Theory]
    [InlineData("ALTER TABLE items DISABLE ROW LEVEL SECURITY")]
    [InlineData("ALTER TABLE items ALTER COLUMN item_id DROP DEFAULT, ADD COLUMN extra text")]
    [InlineData("ALTER TABLE documents DISABLE TRIGGER ALL")]
    [InlineData("CREATE TABLE more (id int)")]
    [InlineData("CREATE FUNCTION more() RETURNS int LANGUAGE sql AS 'SELECT 1'")]
    [InlineData("REVOKE ALL ON items FROM PUBLIC; GRANT DELETE ON items TO PUBLIC")]
    [InlineData("UPDATE structure_steps SET checksum = 'x' WHERE number = 1")]
    [InlineData("DO $$ DECLARE n text; BEGIN SELECT policyname INTO n FROM pg_policies WHERE tablename = 'items' LIMIT 1; EXECUTE format('DROP POLICY %I ON items', n); END $$")]
    public async Task A_database_with_a_changed_structure_is_not_given_to_another_test(string sql)
    {
        var raw = await RawDatabase.CreateAsync(DatabaseKind.Postgres, server);
        await raw.ExecuteAsOwnerAsync(sql);
        var connection = raw.OwnerConnection;
        await raw.DisposeAsync();
        await using var gone = new NpgsqlConnection(connection + ";Pooling=false");
        Assert.Equal(PostgresErrorCodes.InvalidCatalogName, (await Assert.ThrowsAsync<PostgresException>(() => gone.OpenAsync(TestContext.Current.CancellationToken))).SqlState);
    }

    private static string NameOf(RawDatabase raw) => new NpgsqlConnectionStringBuilder(raw.OwnerConnection).Database!;
}
