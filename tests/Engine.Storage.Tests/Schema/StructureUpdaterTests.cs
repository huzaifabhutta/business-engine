using System.Data.Common;
using Engine.Storage.Schema;

namespace Engine.Storage.Tests.Schema;

public sealed class StructureUpdaterTests(PostgresServer server)
{
    private static readonly StructureStep First = new(1, "first", "CREATE TABLE sample_one (business_id {id} NOT NULL, amount BIGINT);\n--@ open sample_one");
    private static readonly StructureStep Second = new(2, "second", "ALTER TABLE sample_one ADD COLUMN note TEXT;");

    [Theory]
    [CombinatorialKinds]
    public async Task Each_step_runs_once_and_in_order(DatabaseKind kind)
    {
        await using var database = await RawDatabase.CreateAsync(kind, server, withStructure: false);

        await database.UpdateAsync("sample", [First]);
        await database.UpdateAsync("sample", [First, Second]);
        await database.UpdateAsync("sample", [First, Second]);

        Assert.Equal(2, await database.ReadAsync<int>("SELECT COUNT(*) FROM structure_steps"));
        Assert.Equal(0, await database.ReadAsync<int>("SELECT COUNT(note) FROM sample_one"));
    }

    [Theory]
    [CombinatorialKinds]
    public async Task A_step_that_fails_leaves_nothing_behind(DatabaseKind kind)
    {
        await using var database = await RawDatabase.CreateAsync(kind, server, withStructure: false);
        var broken = new StructureStep(1, "broken", "CREATE TABLE sample_one (amount BIGINT); CREATE TABLE sample_one (amount BIGINT);");

        await Assert.ThrowsAnyAsync<DbException>(() => database.UpdateAsync("sample", [broken]));

        await database.UpdateAsync("sample", [First]);
        Assert.Equal(1, await database.ReadAsync<int>("SELECT COUNT(*) FROM structure_steps"));
    }

    [Theory]
    [CombinatorialKinds]
    public async Task A_step_changed_after_use_is_noticed(DatabaseKind kind)
    {
        await using var database = await RawDatabase.CreateAsync(kind, server, withStructure: false);
        await database.UpdateAsync("sample", [First]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.UpdateAsync("sample", [First with { Sql = "SELECT 1;" }]));
    }

    [Theory]
    [CombinatorialKinds]
    public async Task A_database_from_a_newer_program_is_refused(DatabaseKind kind)
    {
        await using var database = await RawDatabase.CreateAsync(kind, server, withStructure: false);
        await database.UpdateAsync("sample", [First, Second]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.UpdateAsync("sample", [First]));
    }
}
