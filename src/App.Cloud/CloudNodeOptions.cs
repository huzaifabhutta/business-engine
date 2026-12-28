using Engine.Contracts.Modules;
using Modules.Restaurant;

namespace App.Cloud;

/// <summary>How the cloud program starts.</summary>
/// <param name="Database">How to reach the database, as a user that owns nothing.</param>
public sealed record CloudNodeOptions(string Database)
{
    /// <summary>Explains the program.</summary>
    public const string Usage =
        """
        App.Cloud [--address http://127.0.0.1:5090]
        App.Cloud --prepare
        App.Cloud --allow BUSINESS-ID SITE-ID
        App.Cloud --manage BUSINESS-ID

        --prepare brings the database to the newest structure. It needs ENGINE_DATABASE_OWNER.
        --allow lets a site send its records, and prints its new key. An older key stops working.
        --manage moves the items, prices, staff and settings of a business here. Its sites cannot change them any more.

        The database is named by ENGINE_DATABASE, which must not be a user that owns the tables.
        Sites only connect with https://, so a server for that belongs in front of this program.
        """;

    /// <summary>Where to listen. At first only for this computer.</summary>
    public string Address { get; init; } = "http://127.0.0.1:5090";

    /// <summary>The modules that sites may use. They are the same as in the site program.</summary>
    public IReadOnlyList<IModule> Modules { get; init; } = [new RestaurantModule()];

    /// <summary>The clock.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;
}
