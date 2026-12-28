using System.Data.Common;
using Engine.Core.Refusals;

namespace Engine.Storage.Sync;

/// <summary>What the databases say when settings are changed on the wrong side, and what people read then.</summary>
internal static class SettingsRefusal
{
    /// <summary>A site changes what the cloud manages.</summary>
    public const string InCloud = "settings.managed-in-cloud";

    /// <summary>The cloud changes what the site manages.</summary>
    public const string AtSite = "settings.managed-at-site";

    /// <summary>Translates the fault of a database.</summary>
    /// <returns>The refusal, or null if the fault is about something else.</returns>
    public static RefusedException? From(DbException fault) => fault.Message switch
    {
        var m when m.Contains(InCloud, StringComparison.Ordinal) =>
            new RefusedException("settings.managed-in-cloud", "This is changed online, and then comes to all sites by itself."),
        var m when m.Contains(AtSite, StringComparison.Ordinal) =>
            new RefusedException("settings.managed-at-site", "This business still changes its settings at the site."),
        _ => null,
    };
}
