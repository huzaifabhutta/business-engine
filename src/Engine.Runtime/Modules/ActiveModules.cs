using System.Collections.Frozen;
using System.Globalization;
using Engine.Contracts.Calls;
using Engine.Contracts.Catalog;
using Engine.Contracts.Events;
using Engine.Contracts.Findings;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Runtime.Cash;
using Engine.Runtime.Labels;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Modules;

/// <summary>The modules that one business has switched on.</summary>
public sealed class ActiveModules
{
    /// <summary>More names help nobody.</summary>
    private const int MostNamed = 20;

    private readonly ModuleHost _host;
    private readonly IReadOnlyList<ModuleRegistration> _modules;

    internal ActiveModules(ModuleHost host, IReadOnlyList<ModuleRegistration> modules, IReadOnlyList<string> engineParts)
    {
        (_host, _modules) = (host, modules);
        Parts = [.. modules.Where(m => m.Key != m.Name).Select(m => m.Key), .. engineParts];
        SleepingAttributes = modules.Where(m => m.Key == m.Name).SelectMany(m => m.Parts).Except(modules).SelectMany(p => p.Attributes.Keys).ToFrozenSet();
        Labels = modules.Count == 0 ? LabelBook.Standard : new LabelBook(ReceiptLabels.Standard.Concat(modules.SelectMany(m => m.Labels)));
    }

    /// <summary>The names of the parts that are switched on, of these modules and of the engine.</summary>
    public IReadOnlyList<string> Parts { get; }

    /// <summary>The attributes of the parts that are switched off.</summary>
    internal IReadOnlySet<string> SleepingAttributes { get; }

    /// <summary>The words of the engine, with the modules' own words on top.</summary>
    public LabelBook Labels { get; }

    /// <summary>The reports of the modules.</summary>
    public IEnumerable<IReport> Reports => _modules.SelectMany(m => m.Reports.Values);

    /// <summary>The names of the modules' own permissions.</summary>
    internal IEnumerable<string> Permissions => _modules.SelectMany(m => m.Permissions.Keys);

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

    internal ModuleRegistration Find(string key) => _modules.FirstOrDefault(m => m.Key == key)
        ?? throw new RefusedException("module.off", $"'{key}' is switched off.");

    /// <summary>Finds what is still going on in a part, or in a module with all its parts. What is switched off has nothing.</summary>
    internal async Task<IReadOnlyList<string>> FindOpenAsync(string key, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (key == EngineParts.Credit) return await transaction.Customers.ListDebtorsAsync(MostNamed, cancel).ConfigureAwait(false);
        if (key == EngineParts.Collecting)
            return [.. (await StaffCash.ReadAsync(moment, transaction, cancel).ConfigureAwait(false)).Where(h => h.Total > Money.Zero).Select(h => h.Name).Take(MostNamed)];
        var open = new List<string>();
        foreach (var module in _modules.Where(m => m.Key == key || m.Name == key))
        {
            if (module.OpenWork is { } work)
            {
                open.AddRange(await ModuleRunner.RunAsync(
                    module, async (context, limit) => await work.FindAsync(context, limit).ConfigureAwait(false), moment, transaction, cancel).ConfigureAwait(false));
            }

            // Customers wait for an answer that nobody would give any more. Nobody named them yet, so the staff know them by the time.
            if (module.RequestRules.Count == 0) continue;
            var zone = moment.Settings.ToBusinessDay().TimeZone;
            open.AddRange((await transaction.Waiting.ReadAsync(cancel).ConfigureAwait(false)).Where(w => w.Answer is null)
                .Select(w => TimeZoneInfo.ConvertTime(w.Listed.RequestedAt, zone).ToString("HH:mm", CultureInfo.InvariantCulture)));
        }

        return [.. open.Take(MostNamed)];
    }

    /// <summary>Refuses to switch off what people are still busy with.</summary>
    internal async Task CheckNothingIsOpenAsync(string key, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (await FindOpenAsync(key, moment, transaction, cancel).ConfigureAwait(false) is { Count: > 0 } open)
            throw new RefusedException("module.in-use", $"Still open: {string.Join(", ", open)}.");
    }

    /// <summary>Lets every module look at an order before it is saved.</summary>
    internal async Task CheckOrderAsync(
        OrderDraft order, OrderDraft? before, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        // An order from before keeps what it has. It would otherwise never be finished.
        if (order.Attributes?.FirstOrDefault(a => SleepingAttributes.Contains(a.Key) && before?.Attributes?.GetValueOrDefault(a.Key) != a.Value).Key is { } sleeping)
            throw new RefusedException("module.off", $"The part with '{sleeping}' is switched off.");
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

    /// <summary>Refuses an order from the internet if a module says that too many wait already.</summary>
    /// <returns>What the staff have to know.</returns>
    internal async Task<IReadOnlyList<StaffNotice>> LimitRequestAsync(
        OrderDraft request, WaitingForStaff waiting, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var notices = new List<StaffNotice>();
        foreach (var (module, limiter) in _modules.SelectMany(m => m.RequestLimits.Select(l => (m, l))))
        {
            var notice = await ModuleRunner.RunAsync(
                module, async (context, limit) => await limiter.CheckAsync(request, waiting, context, limit).ConfigureAwait(false), moment, transaction, cancel)
                .ConfigureAwait(false);
            if (notice is not null) notices.Add(notice);
        }

        return notices;
    }

    /// <summary>Whether a call is settled now that the staff accepted an order.</summary>
    internal async Task<bool> IsSettledAsync(CustomerCall call, OrderDraft accepted, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        foreach (var (module, limiter) in _modules.SelectMany(m => m.RequestLimits.Select(l => (m, l))))
        {
            if (await ModuleRunner.RunAsync(module, (_, _) => Task.FromResult(limiter.IsSettled(call, accepted)), moment, transaction, cancel).ConfigureAwait(false)) return true;
        }

        return false;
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
