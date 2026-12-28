using Engine.Contracts.Modules;
using Engine.Contracts.Security;
using Engine.Runtime.Modules;
using Modules.Restaurant;

namespace Engine.Storage.Tests.Modules.Restaurant;

public sealed class RestaurantModuleTests(PostgresServer server) : ModuleRules(server)
{
    [Fact]
    public void Screens_and_receipts_use_the_words_of_a_restaurant()
    {
        var labels = new ModuleHost([CreateModule()]).For(Sample.Settings(Enum.GetValues<StaffRole>().ToDictionary(r => r, _ => Guid.NewGuid())) with { Modules = [RestaurantModule.ModuleName] }).Labels;
        Assert.Equal(("Dish", "Cashier", "ڈش"), (labels.Find("Item", "en"), labels.Find("Operator", "en"), labels.Find("Item", "ur")));
    }

    protected override IModule CreateModule() => new RestaurantModule();
}
