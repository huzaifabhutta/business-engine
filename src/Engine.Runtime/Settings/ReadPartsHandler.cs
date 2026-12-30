using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Runtime.Modules;
using Engine.Runtime.Queries;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Answers <see cref="ReadParts"/>.</summary>
/// <param name="modules">All modules of the program.</param>
public sealed class ReadPartsHandler(ModuleHost modules) : QueryHandler<ReadParts, IReadOnlyList<PartInfo>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<PartInfo>> HandleAsync(
        ReadParts query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var parts = new List<PartInfo>();
        foreach (var name in modules.Names) await AddAsync(name, isModule: true, moment.Settings.Modules.Contains(name)).ConfigureAwait(false);
        foreach (var name in modules.PartsFor(moment.Settings)) await AddAsync(name, isModule: false, moment.Modules.Parts.Contains(name)).ConfigureAwait(false);
        return parts;

        async Task AddAsync(string name, bool isModule, bool isOn) => parts.Add(new PartInfo(
            name, isModule, isOn, isOn ? await moment.Modules.FindOpenAsync(name, moment, transaction, cancel).ConfigureAwait(false) : []));
    }
}
