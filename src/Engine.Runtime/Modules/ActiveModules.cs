using Engine.Contracts.Catalog;
using Engine.Contracts.Events;
using Engine.Contracts.Findings;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Labels;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Modules;

/// <summary>The modules that one business has switched on.</summary>
public sealed class ActiveModules
{
    private readonly ModuleHost _host;
    private readonly IReadOnlyList<ModuleRegistration> _modules;

    internal ActiveModules(ModuleHost host, IReadOnlyList<ModuleRegistration> modules)
    {
        (_host, _modules) = (host, modules);
        Labels = modules.Count == 0 ? LabelBook.Standard : new LabelBook(ReceiptLabels.Standard.Concat(modules.SelectMany(m => m.Labels)));
    }

    /// <summary>The words of the engine, with the modules' own words on top.</summary>
    public LabelBook Labels { get; }

    /// <summary>The reports of the modules.</summary>
    public IEnumerable<IReport> Reports => _modules.SelectMany(m => m.Reports.Values);

    /// <summary>Tells whether a role has a permission of a module.</summary>
    /// <param name="role">The role.</param>
    /// <param name="permission">The name of the permission.</param>
    /// <returns>True when it is allowed.</returns>
    public bool Allows(StaffRole role, string permission) =>
        _modules.Any(m => m.Permissions.TryGetValue(permission, out var lowest) && role >= lowest);

    /// <summary>Tells whether a permission belongs to a module that is switched off.</summary>
    /// <param name="permission">The name of the permission.</param>
    /// <returns>True when the module has to be switched on first.</returns>
    public bool IsSwitchedOff(string permission) => _host.HasPermission(permission) && _modules.All(m => !m.Permissions.ContainsKey(permission));

    /// <summary>Checks the attributes that a module has defined. Others are kept as they are.</summary>
    /// <param name="attributes">The attributes of an item or order.</param>
    public void CheckAttributes(IReadOnlyDictionary<string, string>? attributes)
    {
        foreach (var (name, value) in attributes ?? new Dictionary<string, string>())
        {
            var definition = _modules.Select(m => m.Attributes.GetValueOrDefault(name)).FirstOrDefault(d => d is not null);
            if (definition is not null && !AttributeValues.Fits(definition, value))
                throw new RefusedException("attribute.value-invalid", $"'{value}' does not fit the attribute '{name}'.");
        }
    }

    internal ModuleRegistration Find(string name) => _modules.FirstOrDefault(m => m.Name == name)
        ?? throw new RefusedException("module.off", $"The module '{name}' is switched off.");

    /// <summary>Lets every module look at an order before it is saved.</summary>
    internal async Task CheckOrderAsync(
        OrderDraft order, OrderDraft? before, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        foreach (var (module, check) in _modules.SelectMany(m => m.OrderChecks.Select(c => (m, c))))
        {
            var reason = await ModuleRunner.RunAsync(
                module, async (context, limit) => await check.CheckAsync(order, before, context, limit).ConfigureAwait(false), moment, transaction, cancel)
                .ConfigureAwait(false);
            if (reason is not null) throw new RefusedException("order.refused-by-module", reason);
        }
    }

    /// <summary>Finds how much of each line of an order was started.</summary>
    internal async Task<IReadOnlyDictionary<Guid, decimal>> FindStartedAsync(
        Guid orderId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var started = new Dictionary<Guid, decimal>();
        foreach (var (module, work) in _modules.SelectMany(m => m.StartedWork.Select(w => (m, w))))
        {
            var found = await ModuleRunner.RunAsync(
                module, async (context, limit) => await work.FindAsync(orderId, context, limit).ConfigureAwait(false), moment, transaction, cancel)
                .ConfigureAwait(false);
            foreach (var (line, quantity) in found) started[line] = Math.Max(quantity, started.GetValueOrDefault(line));
        }

        return started;
    }

    /// <summary>Reads what the first module with a catalogue offers, or null if none has one.</summary>
    internal async Task<CatalogOffers?> ReadCatalogAsync(SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        _modules.FirstOrDefault(m => m.Catalog is not null) is { Catalog: { } source } module
            ? await ModuleRunner.RunAsync(module, async (context, limit) => await source.ReadAsync(context, limit).ConfigureAwait(false), moment, transaction, cancel)
                .ConfigureAwait(false)
            : null;

    /// <summary>Asks where an order from the internet belongs. The first module that knows this kind of request decides.</summary>
    internal async Task<RequestDecision?> DecideRequestAsync(
        OrderDraft request, IReadOnlyList<OpenOrder> open, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        foreach (var (module, rule) in _modules.SelectMany(m => m.RequestRules.Select(r => (m, r))))
        {
            var decision = await ModuleRunner.RunAsync(
                module, async (context, limit) => await rule.DecideAsync(request, open, context, limit).ConfigureAwait(false), moment, transaction, cancel)
                .ConfigureAwait(false);
            if (decision is not null) return decision;
        }

        return null;
    }

    /// <summary>The attributes of a line that a customer chose. Without a catalogue of a module, there are no options.</summary>
    internal IReadOnlyDictionary<string, string> DescribeChoice(IReadOnlyList<Guid> optionIds, string? note) =>
        _modules.FirstOrDefault(m => m.Catalog is not null)?.Catalog?.Describe(optionIds, note)
        ?? (note is null ? new Dictionary<string, string>() : new Dictionary<string, string> { [ChoiceAttributes.Note] = note });

    internal async Task CheckSaleAsync(SaleDraft sale, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        foreach (var (module, check) in _modules.SelectMany(m => m.SaleChecks.Select(c => (m, c))))
        {
            var reason = await ModuleRunner.RunAsync(
                module, async (context, limit) => await check.CheckAsync(sale, context, limit).ConfigureAwait(false), moment, transaction, cancel)
                .ConfigureAwait(false);
            if (reason is not null) throw new RefusedException("sale.refused-by-module", reason);
        }
    }

    internal async Task ReactAsync(EventEnvelope engineEvent, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        foreach (var (module, reaction) in _modules.SelectMany(m => m.Reactions.Where(r => r.EventType == engineEvent.Type).Select(r => (m, r.Reaction))))
        {
            await ModuleRunner.RunAsync(
                module,
                async (context, limit) =>
                {
                    await reaction.ReactAsync(engineEvent, context, limit).ConfigureAwait(false);
                    return true;
                },
                moment, transaction, cancel).ConfigureAwait(false);
        }
    }

    internal async Task<IReadOnlyList<ReceiptNote>> ReadNotesAsync(
        Guid documentId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var notes = new List<ReceiptNote>();
        foreach (var (module, source) in _modules.SelectMany(m => m.NoteSources.Select(s => (m, s))))
        {
            notes.AddRange(await ModuleRunner.RunAsync(
                module, async (context, limit) => await source.GetNotesAsync(documentId, context, limit).ConfigureAwait(false), moment, transaction, cancel)
                .ConfigureAwait(false));
        }

        return notes;
    }

    /// <summary>What looks for findings, with the own tables of its module.</summary>
    internal IEnumerable<(IFindingSource Source, ModuleStructure Structure)> FindingSources => _modules.SelectMany(m => m.FindingSources.Select(s => (s, m.Structure)));

    internal (IReport Report, ModuleStructure Structure)? FindReport(string name) =>
        _modules.Where(m => m.Reports.ContainsKey(name)).Select(m => ((IReport, ModuleStructure)?)(m.Reports[name], m.Structure)).FirstOrDefault();
}
