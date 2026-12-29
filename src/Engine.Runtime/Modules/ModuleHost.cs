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

        var repeated = _modules.Values.SelectMany(m => m.Attributes.Keys).GroupBy(a => a).FirstOrDefault(g => g.Count() > 1);
        if (repeated is not null) throw new InvalidOperationException($"Two modules define the attribute '{repeated.Key}'.");
    }

    /// <summary>A program without modules.</summary>
    public static ModuleHost None { get; } = new([]);

    /// <summary>The own tables of all modules, also of those that no business has switched on yet.</summary>
    public IReadOnlyList<ModuleStructure> Structures => [.. _modules.Values.Select(m => m.Structure)];

    internal IEnumerable<ICommandHandler> Commands => _modules.Values.SelectMany(m => m.Commands);

    internal IEnumerable<IQueryHandler> Queries => _modules.Values.SelectMany(m => m.Queries);

    internal IEnumerable<PublicQueryRunner> PublicQueries => _modules.Values.SelectMany(m => m.PublicQueries);

    /// <summary>Finds the modules that a business has switched on.</summary>
    /// <param name="settings">The settings of the business.</param>
    /// <returns>Its modules.</returns>
    public ActiveModules For(SiteSettings settings) => new(this, [.. settings.Modules.Distinct().Select(Find)]);

    /// <summary>Tells whether a permission belongs to a module of this program, switched on or not.</summary>
    internal bool HasPermission(string permission) => _modules.Values.Any(m => m.Permissions.ContainsKey(permission));

    /// <summary>Going on without the module would also skip its checks, so it is better to stop.</summary>
    private ModuleRegistration Find(string name) => _modules.GetValueOrDefault(name)
        ?? throw new RefusedException("module.missing", $"This business uses the module '{name}', which this program does not have. Please update it.");
}
