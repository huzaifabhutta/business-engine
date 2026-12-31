using App.Cloud.Online;
using App.Cloud.Releases;
using App.Shipped;
using Engine.Contracts.Modules;
using Engine.Contracts.Security;
using Engine.Runtime.Security;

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
        App.Cloud --paid BUSINESS-ID SITE-ID YYYY-MM-DD
        App.Cloud --stop-licence BUSINESS-ID SITE-ID
        App.Cloud --continue-licence BUSINESS-ID SITE-ID
        App.Cloud --support NAME
        App.Cloud --release PACKAGE-FILE
        App.Cloud --offer VERSION SITE-ID|everyone
        App.Cloud --withdraw VERSION
        App.Cloud --new-licence-key

        --prepare brings the database to the newest structure. It needs ENGINE_DATABASE_OWNER.
        --allow lets a site send its records, and prints its new key. An older key stops working.
        --replace is for a site whose computer broke. It prints a code for App.Site --replace on the new one. The old one is refused at once.
        --manage moves the items, prices, staff and settings of a business here. Its sites cannot change them any more.
        --invite prints a link that lets an owner join once. It also helps an owner who lost their phone.
        --sites shows how every site is: its version, its licence, when it last sent something, invoices without a tax number, errors and warnings. It needs
          ENGINE_DATABASE_OWNER, and shows nothing that a business sold.
        --paid notes the last day that a site has paid for. The first 30 days after its first real sale are free. A licence is valid for up to 35 days,
          but never longer than 7 days after the last paid day.
        --stop-licence renews the licence of a site no more. It still works until its end, which --sites shows. --continue-licence renews it again.
          The owner sees each of these changes in the activity log.
        --support makes a key for a member of our support. They also need a code from the owner each time.
        --release puts a signed package on the shelf of the cloud. Nobody gets it yet.
        --offer lets one site get a version, or everyone. Begin with a few sites that you can call, and look at --sites the next day.
        --withdraw stops a version. Sites that have not installed it will not. Those that use it already need a newer one.

        --new-licence-key prints a new pair of keys for licences.

        ENGINE_LICENCE_KEY signs the licences of all sites. Keep a copy elsewhere: every program knows its public half, and accepts no other one.
        ENGINE_RELEASES names the folder of the shelf. Without it, no site gets updates.
        The database is named by ENGINE_DATABASE, which must not be a user that owns the tables.
        ENGINE_SECRET_KEY encrypts the secrets of the second step. Make it once with "openssl rand -hex 32", and keep a copy elsewhere:
        without it, every owner has to be invited again.
        ENGINE_SUPPORT names the members of support, such as Ayesha=HASH;Bilal=HASH. --support prints the entry.
        Sites only connect with https://, so a server for that belongs in front of this program.
        """;

    /// <summary>Where to listen. At first only for this computer.</summary>
    public string Address { get; init; } = "http://127.0.0.1:5090";

    /// <summary>The modules that sites may use. They are the same as in the site program.</summary>
    public IReadOnlyList<IModule> Modules { get; init; } = ShippedModules.All;

    /// <summary>The kinds of business that can register. Each has a program of its own.</summary>
    public IReadOnlyList<Kind> Kinds { get; init; } = ShippedModules.Kinds;

    /// <summary>Encrypts what must be read again, such as the secrets of the second step. It has 64 digits from 0 to F.</summary>
    public SecretText? SecretKey { get; init; }

    /// <summary>The private key for licences, or null if this service gives none.</summary>
    public SecretText? LicenceKey { get; init; }

    /// <summary>Who may visit a business when its owner allows it.</summary>
    public IReadOnlyList<SupportMember> Support { get; init; } = [];

    /// <summary>How long it takes to try out one password. Only tests use fewer rounds.</summary>
    internal int PasswordRounds { get; init; } = PinHasher.StandardRounds;

    /// <summary>How long a site waits for orders before it asks again. Servers in between often cut what is silent for longer.</summary>
    internal TimeSpan RequestHold { get; init; } = TimeSpan.FromSeconds(25);

    /// <summary>The versions of the site program, or null if this cloud has none.</summary>
    public ReleaseShelf? Releases { get; init; }

    /// <summary>The clock.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;
}
