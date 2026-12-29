using App.Cloud.Online;
using Engine.Contracts.Modules;
using Engine.Contracts.Security;
using Engine.Runtime.Security;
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
        App.Cloud --replace BUSINESS-ID SITE-ID
        App.Cloud --manage BUSINESS-ID
        App.Cloud --invite BUSINESS-ID SITE-ID OWNER-NAME
        App.Cloud --sites
        App.Cloud --support NAME

        --prepare brings the database to the newest structure. It needs ENGINE_DATABASE_OWNER.
        --allow lets a site send its records, and prints its new key. An older key stops working.
        --replace is for a site whose computer broke. It prints a code for App.Site --replace on the new one. The old one is refused at once.
        --manage moves the items, prices, staff and settings of a business here. Its sites cannot change them any more.
        --invite prints a link that lets an owner join once. It also helps an owner who lost their phone.
        --sites shows how every site is: its version, when it last sent something, invoices without a tax number, errors and warnings. It needs
          ENGINE_DATABASE_OWNER, and shows nothing that a business sold.
        --support makes a key for a member of our support. They also need a code from the owner each time.

        The database is named by ENGINE_DATABASE, which must not be a user that owns the tables.
        ENGINE_SECRET_KEY encrypts the secrets of the second step. Make it once with "openssl rand -hex 32", and keep a copy elsewhere:
        without it, every owner has to be invited again.
        ENGINE_SUPPORT names the members of support, such as Ayesha=HASH;Bilal=HASH. --support prints the entry.
        Sites only connect with https://, so a server for that belongs in front of this program.
        """;

    /// <summary>Where to listen. At first only for this computer.</summary>
    public string Address { get; init; } = "http://127.0.0.1:5090";

    /// <summary>The modules that sites may use. They are the same as in the site program.</summary>
    public IReadOnlyList<IModule> Modules { get; init; } = [new RestaurantModule()];

    /// <summary>Encrypts what must be read again, such as the secrets of the second step. It has 64 digits from 0 to F.</summary>
    public SecretText? SecretKey { get; init; }

    /// <summary>Who may visit a business when its owner allows it.</summary>
    public IReadOnlyList<SupportMember> Support { get; init; } = [];

    /// <summary>How long it takes to try out one password. Only tests use fewer rounds.</summary>
    internal int PasswordRounds { get; init; } = PinHasher.StandardRounds;

    /// <summary>The clock.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;
}
