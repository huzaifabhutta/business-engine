using Engine.Contracts.Modules;
using Engine.Contracts.Security;
using Engine.Runtime.Modules;

namespace Engine.Storage.Tests.Modules;

public sealed class ModuleHostTests
{
    [Theory]
    [InlineData(2, 5)]
    [InlineData(0, 0)]
    public void A_module_for_another_engine_version_stops_the_start_with_a_clear_message(int from, int to)
    {
        var fault = Assert.Throws<InvalidOperationException>(() => new ModuleHost([new FakeModule("shoes", null, new EngineVersionRange(from, to))]));
        Assert.Equal(
            $"The module 'shoes' version 3 works with engine versions {from} to {to}, but this program has engine version 1. Please install versions that belong together.",
            fault.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Shoes")]
    [InlineData("big_shoes")]
    [InlineData("engine")]
    public void A_wrong_module_name_stops_the_start(string name) =>
        Assert.Throws<InvalidOperationException>(() => new ModuleHost([new FakeModule(name)]));

    [Fact]
    public void Two_modules_cannot_add_the_same()
    {
        AssertStops("two modules with the name 'shoes'", new FakeModule("shoes"), new FakeModule("shoes"));
        AssertStops("Two modules define the attribute 'colour'", WithColour("shoes"), WithColour("hats"));
        AssertStops("must start with 'shoes.'", new FakeModule("shoes", r => r.AddPermission("sales.sell", "Sell", StaffRole.Operator)));
    }

    private static FakeModule WithColour(string name) =>
        new(name, r => r.AddAttribute(new AttributeDefinition("colour", AttributeKind.Text, null)));

    private static void AssertStops(string reason, params IModule[] modules) =>
        Assert.Contains(reason, Assert.Throws<InvalidOperationException>(() => new ModuleHost(modules)).Message, StringComparison.Ordinal);
}
