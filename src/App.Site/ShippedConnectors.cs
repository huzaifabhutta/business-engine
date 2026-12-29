using Connectors.Punjab;
using Engine.Contracts.Tax;

namespace App.Site;

/// <summary>The tax authorities that the program can send to. The settings of a site choose one.</summary>
public static class ShippedConnectors
{
    /// <summary>All of them.</summary>
    public static IReadOnlyList<ITaxConnector> All { get; } = [new PunjabConnector(PunjabConnector.ServiceAddress)];
}
