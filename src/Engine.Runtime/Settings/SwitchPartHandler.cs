using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Modules;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Carries out <see cref="SwitchPart"/>.</summary>
/// <param name="modules">The modules that have parts.</param>
public sealed class SwitchPartHandler(ModuleHost modules) : CommandHandler<SwitchPart, IReadOnlyList<string>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool ChangesSettings => true;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<string>> HandleAsync(
        SwitchPart command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (!modules.PartsFor(moment.Settings).Contains(command.Part))
            throw new RefusedException("module.missing", $"There is no part '{command.Part}' that this business could switch.");
        if (!command.IsOn) await moment.Modules.CheckNothingIsOpenAsync(command.Part, moment, transaction, cancel).ConfigureAwait(false);

        var others = moment.Settings.PartsOff.Where(p => p != command.Part);
        var settings = moment.Settings with { PartsOff = command.IsOn ? [.. others] : [.. others, command.Part] };
        await SettingsChange.SwitchAsync(settings, "part.switched", new { command.Part, command.IsOn }, moment, transaction, cancel).ConfigureAwait(false);
        return settings.PartsOff;
    }
}
