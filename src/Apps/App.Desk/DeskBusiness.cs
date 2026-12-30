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

    /// <summary>Begins to work for the person who signed in.</summary>
    /// <param name="desk">The app.</param>
    /// <param name="site">The site.</param>
    /// <param name="person">The person.</param>
    internal abstract IDeskPlaces Open(Desk desk, SiteInfo site, StaffInfo person);
}
