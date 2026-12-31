using Engine.Contracts.Modules;

namespace Modules.Kiosk;

/// <summary>The smallest kind of business, only for tests. It sells what is in the list of items, and has nothing of its own but words and a page.</summary>
public sealed class KioskModule : IModule
{
    /// <summary>The name in the settings of a site.</summary>
    public const string ModuleName = "kiosk";

    /// <inheritdoc/>
    public string Name => ModuleName;

    /// <inheritdoc/>
    public int Version => 1;

    /// <inheritdoc/>
    public EngineVersionRange Engine { get; } = new(1, 1);

    /// <inheritdoc/>
    public void Register(IModuleRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.AddLabel("Station", "en", "Kiosk window");
        registry.AddLabel("Station", "ur", "کھوکھا");
    }
}
