using App.Cloud;

namespace App.Admin;

/// <summary>How the admin program starts.</summary>
/// <param name="Cloud">What the online service uses too: the database as a user that owns nothing, the keys and the shelf with the versions.</param>
/// <param name="OwnerDatabase">The database as the user that owns the tables. Only this program lists all businesses.</param>
internal sealed record AdminOptions(CloudNodeOptions Cloud, string OwnerDatabase)
{
    /// <summary>Explains the program.</summary>
    public const string Usage =
        """
        App.Admin [--address http://127.0.0.1:5095]
        App.Admin --invite SIGN-IN-NAME NAME

        This program is for our own team. It adds businesses, gives licence keys and records payments. Give it an address of its own, and let nobody else
        reach it. It speaks only http, so a server for https belongs in front of it.

        --invite prints a link that lets an admin join once. Use it for the first one, and if no admin can sign in any more.

        It reads the same ENGINE_DATABASE, ENGINE_SECRET_KEY and ENGINE_RELEASES as App.Cloud, and
        ENGINE_DATABASE_OWNER  the database as the user that owns the tables. App.Cloud --prepare must have run with it.
        ENGINE_ONLINE_ADDRESS  the address of the online service, such as https://online.example.com, for the links to owners.
        """;

    /// <summary>Where to listen.</summary>
    public string Address { get; init; } = "http://127.0.0.1:5095";

    /// <summary>Where owners reach the online service, or null if it is not known.</summary>
    public Uri? Online { get; init; }
}
