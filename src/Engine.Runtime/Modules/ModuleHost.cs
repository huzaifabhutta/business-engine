using Engine.Contracts.Modules;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;

namespace Engine.Runtime.Modules;

/// <summary>The modules that this program was shipped with. Each business switches on the ones it needs.</summary>
public sealed class ModuleHost
{
    private readonly Dictionary<string, ModuleRegistration> _modules = [];

    /// <summary>Lets each module register, and stops the start-up when something is wrong.</summary>
    /// <param name="modules">The modules.</param>
    public ModuleHost(IEnumerable<IModule> modules)
    {
        foreach (var module in modules)
        {
            if (!_modules.TryAdd(module.Name, new ModuleRegistration(module)))
                throw new InvalidOperationException($"There are two modules with the name '{module.Name}'.");
        }

        var repeated = Registrations.SelectMany(m => m.Attributes.Keys).GroupBy(a => a).FirstOrDefault(g => g.Count() > 1);
        if (repeated is not null) throw new InvalidOperationException($"Two modules define the attribute '{repeated.Key}'.");
        if (Registrations.GroupBy(m => m.Name).FirstOrDefault(g => g.Count(m => m.Catalog is not null) > 1) is { } two)
            throw new InvalidOperationException($"The module '{two.Key}' adds two catalogues.");
    }

    /// <summary>A program without modules.</summary>
    public static ModuleHost None { get; } = new([]);

    /// <summary>The own tables of all modules, also of those that no business has switched on yet.</summary>
    public IReadOnlyList<ModuleStructure> Structures => [.. _modules.Values.Select(m => m.Structure)];

    /// <summary>All modules, each followed by its parts.</summary>
    private IEnumerable<ModuleRegistration> Registrations => _modules.Values.SelectMany(m => m.Parts.Prepend(m));

    internal IEnumerable<ICommandHandler> Commands => Registrations.SelectMany(m => m.Commands);

    internal IEnumerable<IQueryHandler> Queries => Registrations.SelectMany(m => m.Queries);

    internal IEnumerable<PublicQueryRunner> PublicQueries => Registrations.SelectMany(m => m.PublicQueries);

    /// <summary>Finds the modules that a business has switched on.</summary>
    /// <param name="settings">The settings of the business.</param>
    /// <returns>Its modules.</returns>
    public ActiveModules For(SiteSettings settings) => new(
        this, [.. settings.Modules.Distinct().Select(Find).SelectMany(m => m.Parts.Where(p => !settings.PartsOff.Contains(p.Key)).Prepend(m))],
        [.. EngineParts.All.Except(settings.PartsOff)]);

    /// <summary>The names of all modules, in the order in which the program has them.</summary>
    internal IEnumerable<string> Names => _modules.Keys;

    /// <summary>The names of all parts that a business can switch: those of its modules, and those of the engine.</summary>
    internal IReadOnlyList<string> PartsFor(SiteSettings settings) =>
        [.. settings.Modules.Distinct().Select(Find).SelectMany(m => m.Parts.Select(p => p.Key)), .. EngineParts.All];

    /// <summary>How the events and the activity log call the commands of all modules.</summary>
    public IReadOnlyList<string> CommandActions => [.. Registrations.SelectMany(m => m.CommandActions)];

    /// <summary>What the activity log shows only to some, with the permission that they need. Modules that are switched off are part of it.</summary>
    internal IEnumerable<(string Action, string Permission)> PrivateActions => Registrations.SelectMany(m => m.PrivateActions.Select(a => (a.Key, a.Value)));

    /// <summary>Tells whether a permission belongs to a module of this program, switched on or not.</summary>
    internal bool HasPermission(string permission) => Registrations.Any(m => m.Permissions.ContainsKey(permission));

    /// <summary>Going on without the module would also skip its checks, so it is better to stop.</summary>
    private ModuleRegistration Find(string name) => _modules.GetValueOrDefault(name)
        ?? throw new RefusedException("module.missing", $"This business uses the module '{name}', which this program does not have. Update it.");
}
