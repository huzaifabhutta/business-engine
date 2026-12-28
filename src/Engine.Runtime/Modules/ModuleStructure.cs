namespace Engine.Runtime.Modules;

/// <summary>The structure steps of a module's own tables.</summary>
/// <param name="Module">The name of the module. Its tables start with it.</param>
/// <param name="Steps">The steps in their order.</param>
public sealed record ModuleStructure(string Module, IReadOnlyList<(string Name, string Sql)> Steps)
{
    /// <summary>The tables that hold settings. They are changed either at the site or in the cloud.</summary>
    public IReadOnlyList<string> SettingsTables { get; init; } = [];
}
