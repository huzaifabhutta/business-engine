using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Modules;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Carries out <see cref="SwitchModule"/>.</summary>
/// <param name="modules">The modules that can be switched on.</param>
public sealed class SwitchModuleHandler(ModuleHost modules) : CommandHandler<SwitchModule, IReadOnlyList<string>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool ChangesSettings => true;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<string>> HandleAsync(
        SwitchModule command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var others = moment.Settings.Modules.Where(m => m != command.Module);
        var settings = moment.Settings with { Modules = command.IsOn ? [.. others, command.Module] : [.. others] };
        settings.Check();
        _ = modules.For(settings);
        var version = await transaction.Settings.AddAsync(settings, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("settings.applied", moment, new { version }, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "module.switched", null, new { command.Module, command.IsOn, version }, cancel).ConfigureAwait(false);
        return settings.Modules;
    }
}
