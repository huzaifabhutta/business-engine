using Engine.Contracts.Modules;
using Engine.Contracts.Security;
using Engine.Runtime.Modules;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Modules;

namespace Modules.Restaurant.Tests;

public sealed class RestaurantModuleTests(PostgresServer server) : ModuleRules(server)
{
    [Fact]
    public void Every_table_whose_rows_change_is_either_a_setting_or_daily_work()
    {
        var structure = new ModuleHost([new RestaurantModule()]).Structures.Single();
        var open = structure.Steps.SelectMany(s => s.Sql.Split('\n')).Where(l => l.StartsWith("--@ open ", StringComparison.Ordinal)).Select(l => l["--@ open ".Length..].Trim());
        string[] work = ["restaurant_tickets", "restaurant_sent", "restaurant_paid_tables"];
        Assert.Equal(open.Order(), structure.SettingsTables.Concat(work).Order());
    }

    [Fact]
    public void Screens_and_receipts_use_the_words_of_a_restaurant()
    {
        var labels = new ModuleHost([CreateModule()]).For(Sample.Settings(Enum.GetValues<StaffRole>().ToDictionary(r => r, _ => Guid.NewGuid())) with { Modules = [RestaurantModule.ModuleName] }).Labels;
        Assert.Equal(("Item", "Cashier", "آئٹم"), (labels.Find("Item", "en"), labels.Find("Operator", "en"), labels.Find("Item", "ur")));
    }

    protected override IModule CreateModule() => new RestaurantModule();
}
