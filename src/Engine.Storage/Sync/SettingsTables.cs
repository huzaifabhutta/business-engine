using Engine.Runtime.Modules;

namespace Engine.Storage.Sync;

/// <summary>The tables that hold settings. They are changed either at the site or in the cloud, but never in both.</summary>
internal static class SettingsTables
{
    /// <summary>The settings of each site. Every version is kept.</summary>
    public const string OfSites = "site_settings";

    private static readonly string[] Engine = [OfSites, "items"];

    /// <summary>All of them, with those of the modules.</summary>
    public static IReadOnlyList<string> All(IEnumerable<ModuleStructure> modules) => [.. Engine, .. modules.SelectMany(m => m.SettingsTables)];
}
