using Engine.Contracts.Modules;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Runtime.Modules;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Modules;

/// <summary>What every module must pass. Derive from it, and give it the module.</summary>
public abstract class ModuleRules(PostgresServer server)
{
    protected abstract IModule CreateModule();

    [Fact]
    public void It_registers_and_starts_with_this_engine() => Assert.NotNull(new ModuleHost([CreateModule()]));

    [Fact]
    public void It_uses_nothing_of_the_engine_but_the_contracts() => Assert.Equal(
        ["Engine.Contracts"],
        CreateModule().GetType().Assembly.GetReferencedAssemblies().Select(a => a.Name!)
            .Where(n => n.StartsWith("Engine.", StringComparison.Ordinal) || n.StartsWith("Modules.", StringComparison.Ordinal)));

    [Theory]
    [OnEachDatabase]
    public async Task Its_tables_start_with_its_name_and_starting_again_changes_nothing(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.InstallAsync();
        var before = await TablesAsync(site);
        await site.InstallAsync(CreateModule());
        var added = (await TablesAsync(site)).Except(before).ToArray();
        await site.InstallAsync(CreateModule());

        Assert.All(added, t => Assert.StartsWith($"{CreateModule().Name}_", t, StringComparison.Ordinal));
        Assert.Equal(before.Length + added.Length, (await TablesAsync(site)).Length);
    }

    [Fact]
    public async Task Its_tables_show_only_the_chosen_business()
    {
        await using var site = await TestSite.CreateAsync(DatabaseKind.Postgres, server);
        await site.InstallAsync();
        var before = await TablesAsync(site);
        await site.InstallAsync(CreateModule());
        foreach (var table in (await TablesAsync(site)).Except(before))
        {
            Assert.Equal(1, await site.Raw.ReadAsync<long>(
                $"SELECT COUNT(*) FROM pg_class c JOIN pg_policy p ON p.polrelid = c.oid WHERE c.relname = '{table}' AND c.relrowsecurity AND c.relforcerowsecurity"));
        }
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_plain_item_can_still_be_sold_and_printed(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.InstallAsync(CreateModule());
        var till = await Till.OpenAsync(site, CreateModule().Name);
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));

        Assert.Equal(2_204, (await till.SendAsync(new CompleteSale(sale))).Total);
        Assert.Equal(2_204, (await till.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper))).Total);
    }

    private static async Task<string[]> TablesAsync(TestSite site) => (await site.Raw.ReadAsync<string>(site.Raw.Kind == DatabaseKind.Sqlite
        ? "SELECT group_concat(name) FROM (SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name)"
        : "SELECT string_agg(tablename, ',' ORDER BY tablename COLLATE \"C\") FROM pg_tables WHERE schemaname = 'public'")).Split(',');
}
