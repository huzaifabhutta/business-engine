using System.Text.RegularExpressions;
using Engine.Contracts.Catalog;
using Engine.Contracts.Commands;
using Engine.Contracts.Events;
using Engine.Contracts.Findings;
using Engine.Contracts.Modules;
using Engine.Contracts.Orders;
using Engine.Contracts.Queries;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Labels;
using Engine.Runtime.Queries;

namespace Engine.Runtime.Modules;

/// <summary>Everything that one module added when the program started.</summary>
internal sealed partial class ModuleRegistration : IModuleRegistry
{
    private readonly List<(string Name, string Sql)> _steps = [];
    private readonly List<string> _settings = [];
    private readonly bool _isPart;

    public ModuleRegistration(IModule module)
    {
        Key = Name = module.Name;
        if (!ModuleName().IsMatch(Name) || Name == "engine")
            throw new InvalidOperationException($"The module name '{Name}' must be small letters and digits, and not 'engine'.");
        if (EngineVersion.Current < module.Engine.From || EngineVersion.Current > module.Engine.To)
        {
            throw new InvalidOperationException(
                $"The module '{Name}' version {module.Version} works with engine versions {module.Engine.From} to {module.Engine.To}, "
                + $"but this program has engine version {EngineVersion.Current}. Install versions that belong together.");
        }

        Structure = new ModuleStructure(Name, _steps) { SettingsTables = _settings };
        module.Register(this);
    }

    /// <summary>A part writes its tables into the lists of its module, because they are made in any case.</summary>
    private ModuleRegistration(ModuleRegistration owner, string part)
    {
        if (!PartName().IsMatch(part)) throw new InvalidOperationException($"The part name '{part}' must be small letters, digits and dashes.");
        (Name, Key, Structure, _steps, _settings, _isPart) = (owner.Name, $"{owner.Name}.{part}", owner.Structure, owner._steps, owner._settings, true);
    }

    /// <summary>The name of the module, also for its parts.</summary>
    public string Name { get; }

    /// <summary>What it is switched by: the name of the module, or of the module and the part.</summary>
    public string Key { get; }

    /// <summary>What a business can switch off alone.</summary>
    public List<ModuleRegistration> Parts { get; } = [];

    /// <summary>What says whether something is still going on, or null.</summary>
    public IOpenWork? OpenWork { get; private set; }

    public ModuleStructure Structure { get; }

    public List<ISaleCheck> SaleChecks { get; } = [];

    public List<IOrderCheck> OrderChecks { get; } = [];

    /// <summary>What customers can choose from, or null if the module does not say.</summary>
    public ICatalogSource? Catalog { get; private set; }

    /// <summary>What says where an order from the internet belongs.</summary>
    public List<IRequestRule> RequestRules { get; } = [];

    /// <summary>What says how many orders from the internet can wait.</summary>
    public List<IRequestLimit> RequestLimits { get; } = [];

    /// <summary>What knows which work was started.</summary>
    public List<IStartedWork> StartedWork { get; } = [];

    public List<(string EventType, IEventReaction Reaction)> Reactions { get; } = [];

    public Dictionary<string, StaffRole> Permissions { get; } = [];

    public Dictionary<string, AttributeDefinition> Attributes { get; } = [];

    public List<Label> Labels { get; } = [];

    public List<IReceiptNoteSource> NoteSources { get; } = [];

    public Dictionary<string, IReport> Reports { get; } = [];

    /// <summary>What looks for findings.</summary>
    public List<IFindingSource> FindingSources { get; } = [];

    public List<ICommandHandler> Commands { get; } = [];

    /// <summary>How the activity log calls the commands.</summary>
    public List<string> CommandActions { get; } = [];

    /// <summary>What the activity log shows only to some, with the permission that they need.</summary>
    public Dictionary<string, string> PrivateActions { get; } = [];

    public List<IQueryHandler> Queries { get; } = [];

    /// <summary>What the program can ask for customers.</summary>
    public List<PublicQueryRunner> PublicQueries { get; } = [];

    public IModuleRegistry AddPart(string name)
    {
        if (_isPart) throw new InvalidOperationException($"The part '{Key}' cannot have parts.");
        var part = new ModuleRegistration(this, name);
        if (Parts.Any(p => p.Key == part.Key)) throw new InvalidOperationException($"There are two parts with the name '{part.Key}'.");
        Parts.Add(part);
        return part;
    }

    public void AddOpenWork(IOpenWork work) => OpenWork = OpenWork is null
        ? work : throw new InvalidOperationException($"'{Key}' says twice what is still going on.");

    public void AddStructureStep(string name, string sql) => _steps.Add((name, sql));

    public void AddSettings(params ReadOnlySpan<string> tables) => _settings.AddRange(tables);

    public void AddCommand<TCommand, TResult>(IModuleCommandHandler<TCommand, TResult> handler)
        where TCommand : ICommand<TResult>
        where TResult : notnull
    {
        var adapter = new ModuleCommandAdapter<TCommand, TResult>(Name, Key, handler);
        Commands.Add(adapter);
        CommandActions.Add(adapter.Action);
        if (handler.IsPrivate) PrivateActions.Add(adapter.Action, handler.Permission);
    }

    public void AddQuery<TQuery, TResult>(IModuleQueryHandler<TQuery, TResult> handler)
        where TQuery : IQuery<TResult>
        where TResult : notnull => Queries.Add(new ModuleQueryAdapter<TQuery, TResult>(Name, Key, handler));

    public void AddPublicQuery<TQuery, TResult>(IPublicQueryHandler<TQuery, TResult> handler)
        where TQuery : IQuery<TResult>
        where TResult : notnull => PublicQueries.Add(PublicQueryRunner.Create(Key, handler));

    public void AddSaleCheck(ISaleCheck check) => SaleChecks.Add(check);

    public void AddOrderCheck(IOrderCheck check) => OrderChecks.Add(check);

    public void AddCatalog(ICatalogSource source) => Catalog = Catalog is null
        ? source : throw new InvalidOperationException($"The module '{Name}' adds two catalogues.");

    public void AddRequestRule(IRequestRule rule) => RequestRules.Add(rule);

    public void AddRequestLimit(IRequestLimit limit) => RequestLimits.Add(limit);

    public void AddStartedWork(IStartedWork work) => StartedWork.Add(work);

    public void AddEventReaction(string eventType, IEventReaction reaction) => Reactions.Add((eventType, reaction));

    public void AddPermission(string name, string description, StaffRole lowestRole) => Permissions.Add(OwnName(name), lowestRole);

    public void AddAttribute(AttributeDefinition definition) => Attributes.Add(definition.Name, definition);

    public void AddLabel(string engineName, string language, string label) => Labels.Add(new Label(engineName, language, label));

    public void AddReceiptNotes(IReceiptNoteSource source) => NoteSources.Add(source);

    public void AddReport(IReport report) => Reports.Add(OwnName(report.Name), report);

    public void AddFindings(IFindingSource source) => FindingSources.Add(source);

    /// <summary>With the module's name in front, two modules can never add the same.</summary>
    private string OwnName(string name) => name.StartsWith($"{Name}.", StringComparison.Ordinal)
        ? name
        : throw new InvalidOperationException($"'{name}' must start with '{Name}.', because the module '{Name}' adds it.");

    [GeneratedRegex("^[a-z][a-z0-9]{1,29}$")]
    private static partial Regex ModuleName();

    [GeneratedRegex("^[a-z][a-z0-9-]{1,29}$")]
    private static partial Regex PartName();
}
