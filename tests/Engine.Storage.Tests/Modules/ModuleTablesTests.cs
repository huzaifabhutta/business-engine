using Engine.Contracts.Commands;
using Engine.Contracts.Sales;
using Engine.Runtime.Modules;
using Engine.Storage.Schema;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Modules;

public sealed class ModuleTablesTests(PostgresServer server)
{
    [Theory]
    [InlineData("SELECT * FROM documents WHERE business_id = @business")]
    [InlineData("SELECT * FROM fake_notes f, staff_pins p WHERE f.business_id = @business")]
    [InlineData("DELETE FROM audit_entries WHERE business_id = @business")]
    [InlineData("SELECT * FROM clothing_variants WHERE business_id = @business")]
    [InlineData("SELECT * FROM fake_notes")]
    [InlineData("DROP TABLE fake_notes -- @business")]
    [InlineData("SELECT * FROM sqlite_master WHERE name = @business")]
    public async Task Sql_outside_the_own_tables_or_without_the_business_is_refused(string sql)
    {
        await using var till = await OpenAsync(DatabaseKind.Sqlite, FakeModule.OnSale((context, cancel) => context.Tables.ExecuteAsync(sql, cancel)));
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => SellAsync(till));
        Assert.Equal("module.failed", refusal.Code);
        Assert.IsType<InvalidOperationException>(refusal.InnerException);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_module_writes_together_with_the_sale_and_sees_only_its_own_business(DatabaseKind kind)
    {
        var seen = new List<string>();
        var module = FakeModule.OnSale(async (context, cancel) =>
        {
            await context.Tables.ExecuteAsync(
                "INSERT INTO fake_notes (business_id, note) VALUES (@business, @note)", cancel, ("note", $"{context.BusinessId} {context.BusinessDate}"));
            seen.AddRange(await context.Tables.QueryAsync("SELECT note FROM fake_notes WHERE business_id = @business", r => r.Text("note"), cancel));
        });
        await using var till = await OpenAsync(kind, module);
        await SellAsync(till);
        Assert.Equal([$"{till.Site.Business} {new DateOnly(2026, 12, 28)}"], seen);

        seen.Clear();
        till.Site.SwitchTo(Guid.NewGuid());
        await SellAsync(await Till.OpenAsync(till.Site, "fake"));
        Assert.StartsWith(till.Site.Business.ToString(), Assert.Single(seen), StringComparison.Ordinal);
        Assert.Equal(2, await till.Site.Raw.ReadAsync<long>("SELECT COUNT(*) FROM fake_notes"));
    }

    [Theory]
    [InlineData("CREATE TABLE notes (business_id {id} NOT NULL);\n--@ open notes", "must start with 'fake_'")]
    [InlineData("CREATE TABLE fake_notes (business_id {id} NOT NULL);", "needs a line")]
    [InlineData("CREATE TABLE fake_notes (sale_id {id} REFERENCES documents (document_id));\n--@ open fake_notes", "belongs to the engine")]
    [InlineData("ALTER TABLE hats_sizes ADD COLUMN note TEXT", "cannot use the table 'hats_sizes'")]
    public void A_structure_step_with_a_foreign_or_unprotected_table_is_refused(string sql, string reason)
    {
        var fault = Assert.Throws<InvalidOperationException>(() => ModuleTableRules.Check(new ModuleStructure("fake", [("step", sql)])));
        Assert.Contains(reason, fault.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("fake_sold")]
    [InlineData("items")]
    [InlineData("fake_missing")]
    public void Only_an_open_table_of_the_module_can_hold_settings(string table)
    {
        const string Sql = "CREATE TABLE fake_notes (business_id {id});\n--@ open fake_notes\nCREATE TABLE fake_sold (business_id {id});\n--@ protect fake_sold";
        ModuleTableRules.Check(new ModuleStructure("fake", [("step", Sql)]) { SettingsTables = ["fake_notes"] });
        var fault = Assert.Throws<InvalidOperationException>(() => ModuleTableRules.Check(new ModuleStructure("fake", [("step", Sql)]) { SettingsTables = [table] }));
        Assert.Contains(table, fault.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_module_cannot_store_amounts_that_are_not_whole()
    {
        await using var till = await OpenAsync(DatabaseKind.Sqlite, FakeModule.OnSale((context, cancel) =>
            context.Tables.ExecuteAsync("INSERT INTO fake_notes (business_id, note) VALUES (@business, @note)", cancel, ("note", 1.5m))));
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => SellAsync(till));
        Assert.Contains("whole paisa", refusal.InnerException!.Message, StringComparison.Ordinal);
    }

    private static Task<CompletedSale> SellAsync(Till till) => till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));

    private async Task<Till> OpenAsync(DatabaseKind kind, FakeModule module)
    {
        var site = await TestSite.CreateAsync(kind, server);
        await site.InstallAsync(module);
        return await Till.OpenAsync(site, module.Name);
    }
}
