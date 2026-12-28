using Engine.Contracts.Events;
using Engine.Contracts.Modules;

namespace Engine.Storage.Tests.Modules;

/// <summary>A module that adds whatever a test needs.</summary>
internal sealed class FakeModule(string name, Action<IModuleRegistry>? register = null, EngineVersionRange? engine = null) : IModule
{
    public string Name => name;

    public int Version => 3;

    public EngineVersionRange Engine => engine ?? new EngineVersionRange(1, 1);

    public void Register(IModuleRegistry registry) => register?.Invoke(registry);

    /// <summary>A module that does something whenever a sale is completed.</summary>
    public static FakeModule OnSale(Func<ModuleContext, CancellationToken, Task> react) => On(["sale.completed"], react);

    /// <summary>A module that does something whenever one of these events happens.</summary>
    public static FakeModule On(string[] events, Func<ModuleContext, CancellationToken, Task> react) => new("fake", r =>
    {
        r.AddStructureStep("notes", Table("fake_notes"));
        foreach (var type in events) r.AddEventReaction(type, new Reaction(react));
    });

    public static string Table(string table) =>
        $"CREATE TABLE {table} (business_id {{id}} NOT NULL, note TEXT NOT NULL);\n--@ open {table}\n";

    private sealed class Reaction(Func<ModuleContext, CancellationToken, Task> react) : IEventReaction
    {
        public Task ReactAsync(EventEnvelope engineEvent, ModuleContext context, CancellationToken cancel) => react(context, cancel);
    }
}
