using App.Screens;
using Engine.Contracts.Security;

namespace App.Desk;

/// <summary>The screens of one kind of business. The app shows them if the site has its module switched on.</summary>
public abstract class DeskBusiness
{
    /// <summary>The name of the module.</summary>
    public abstract string ModuleName { get; }

    /// <summary>Its words by their name. Some of them can replace a shared one.</summary>
    public abstract IReadOnlyDictionary<string, ScreenWord> Words { get; }

    /// <summary>Whether it has something to show on a display where nobody signs in.</summary>
    /// <param name="site">The site.</param>
    internal virtual bool HasDisplays(SiteInfo site) => false;

    /// <summary>Where the business has work printed, such as preparation. A printer can be linked to each of these names.</summary>
    /// <param name="desk">The app, with somebody signed in who may connect printers.</param>
    /// <returns>The names. None if everything goes over the counter.</returns>
    internal virtual Task<IReadOnlyList<string>> ReadDestinationsAsync(Desk desk) => Task.FromResult<IReadOnlyList<string>>([]);

    /// <summary>Begins to work for the person who signed in.</summary>
    /// <param name="desk">The app.</param>
    /// <param name="site">The site.</param>
    /// <param name="person">The person.</param>
    internal abstract IDeskPlaces Open(Desk desk, SiteInfo site, StaffInfo person);
}
