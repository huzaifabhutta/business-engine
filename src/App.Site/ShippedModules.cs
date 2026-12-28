using Engine.Contracts.Modules;
using Modules.Restaurant;

namespace App.Site;

/// <summary>The modules that are part of the program. Each business switches on what it needs.</summary>
public static class ShippedModules
{
    /// <summary>All of them.</summary>
    public static IReadOnlyList<IModule> All { get; } = [new RestaurantModule()];
}
