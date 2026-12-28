using Engine.Contracts.Modules;
using Engine.Contracts.Security;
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
        App.Cloud --invite BUSINESS-ID SITE-ID OWNER-NAME

        --prepare brings the database to the newest structure. It needs ENGINE_DATABASE_OWNER.
        --allow lets a site send its records, and prints its new key. An older key stops working.
        --manage moves the items, prices, staff and settings of a business here. Its sites cannot change them any more.
        --invite prints a link that lets an owner join once. It also helps an owner who lost their phone.

        The database is named by ENGINE_DATABASE, which must not be a user that owns the tables.
        ENGINE_SECRET_KEY encrypts the secrets of the second step. Make it once with "openssl rand -hex 32", and keep a copy elsewhere:
        without it, every owner has to be invited again.
        Sites only connect with https://, so a server for that belongs in front of this program.
        """;

    /// <summary>Where to listen. At first only for this computer.</summary>
    public string Address { get; init; } = "http://127.0.0.1:5090";

    /// <summary>The modules that sites may use. They are the same as in the site program.</summary>
    public IReadOnlyList<IModule> Modules { get; init; } = [new RestaurantModule()];

    /// <summary>Encrypts what must be read again, such as the secrets of the second step. It has 64 digits from 0 to F.</summary>
    public SecretText? SecretKey { get; init; }

    /// <summary>The clock.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;
}
