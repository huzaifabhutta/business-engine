using App.DemoKit;
using App.Updates;
using Engine.Contracts.Modules;

namespace App.Shipped;

/// <summary>What is inside this program: one kind of business in an edition, and all of them in the online service.</summary>
public static class ShippedModules
{
    /// <summary>The kinds of business.</summary>
    public static IReadOnlyList<Kind> Kinds { get; } = KindList.Read();

    /// <summary>The modules of the kinds, and those that several kinds can have.</summary>
    public static IReadOnlyList<IModule> All { get; } = [.. Kinds.Select(k => k.Module), .. KindList.ReadFeatures()];

    /// <summary>What a new site has switched on. The rest is switched on in the settings.</summary>
    public static IReadOnlyList<string> AtStart => [Own.Module.Name];

    private static Kind Own => Kinds.Single(k => k.Program == ThisProgram.Name);

    /// <summary>Makes the invented business of a demonstration.</summary>
    /// <param name="time">Its clock.</param>
    /// <returns>The business.</returns>
    public static IDemoBusiness Demonstrate(DemoTime time) => Own.Demonstrate(time);
}
