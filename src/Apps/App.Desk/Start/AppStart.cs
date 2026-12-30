using App.Site;
using App.Site.Sharing;

namespace App.Desk.Start;

/// <summary>What someone wants from the program, by the words behind its name.</summary>
/// <param name="Site">How the site of this computer runs.</param>
public sealed record AppStart(SiteNodeOptions Site)
{
    /// <summary>Explains the program.</summary>
    public const string Usage =
        """
        BusinessEngine                               opens the app, and runs the site if this computer has no service for it
        BusinessEngine --connect http://192.168.1.10:5080
                                                     opens the app for a site on another computer. What it sends there is encrypted,
                                                     so first open the same address in the browser and follow the steps
        BusinessEngine --until-input-ends [...]      runs the site without a window, for the launcher

        Everything else is as for App.Site:

        """ + SiteNodeOptions.Usage;

    /// <summary>The site on another computer, or null for the one on this computer.</summary>
    public Uri? OtherComputer { get; private init; }

    /// <summary>Whether to run without a window.</summary>
    public bool HasNoWindow { get; private init; }

    /// <summary>Whether a person typed it and waits for an answer.</summary>
    public bool HasReader => Site.IsForOneThing && !Site.IsTrial;

    /// <summary>Reads the words.</summary>
    /// <param name="args">The words behind the name of the program.</param>
    /// <returns>What to do, or null if something is not understood.</returns>
    public static AppStart? Read(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args is ["--connect", var address])
        {
            return Uri.TryCreate(address, UriKind.Absolute, out var other) && other.Scheme is "http" or "https"
                ? new AppStart(SiteNodeOptions.Read([])!) { OtherComputer = Encrypt(other) }
                : null;
        }

        return SiteNodeOptions.Read(args) is { } site ? new AppStart(site) { HasNoWindow = site.EndsWithInput || site.IsForOneThing } : null;
    }

    /// <summary>The main computer shows the address where a new device begins. Everything else is only at the encrypted one beside it.</summary>
    private static Uri Encrypt(Uri shown) =>
        shown.Scheme == Uri.UriSchemeHttps || shown.IsLoopback ? shown : new Uri(new SharedAddress(shown.Host, shown.Port).Encrypted);
}
