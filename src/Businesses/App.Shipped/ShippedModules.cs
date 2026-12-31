using App.DemoKit;
using Demo.Restaurant;
using Engine.Contracts.Modules;
using Modules.Restaurant;
using Modules.SelfOrdering;

namespace App.Shipped;

/// <summary>
/// The modules that are part of the program. Each business switches on what it needs. Only this project knows them all, so another kind of
/// business is added here.
/// </summary>
public static class ShippedModules
{
    /// <summary>All of them.</summary>
    public static IReadOnlyList<IModule> All { get; } = [new RestaurantModule(), new SelfOrderingModule()];

    /// <summary>What a new business begins with. Orders from guests come over the internet, so somebody has to switch them on who knows about it.</summary>
    public static IReadOnlyList<string> AtStart { get; } = [.. All.Select(m => m.Name).Where(n => n != SelfOrderingModule.ModuleName)];

    /// <summary>Makes the invented business that the demonstration shows.</summary>
    /// <param name="time">When it plays.</param>
    /// <returns>The business.</returns>
    public static IDemoBusiness Demonstrate(DemoTime time) => new RestaurantDemonstration(time);
}
