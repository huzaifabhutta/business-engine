using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Modules;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Carries out <see cref="ApplySettings"/>.</summary>
/// <param name="modules">The modules that can be switched on.</param>
public sealed class ApplySettingsHandler(ModuleHost modules) : CommandHandler<ApplySettings, int>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool ChangesSettings => true;

    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(
        ApplySettings command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        command.Settings.Check();
        _ = modules.For(command.Settings);

        // Someone else may have no PIN yet. Then nobody could sign in as an owner any more.
        if (!command.Settings.IsOwner(moment.Operator.UserId))
            throw new RefusedException("settings.own-role", "You cannot take away your own role as an owner.");

        var version = await transaction.Settings.AddAsync(command.Settings, cancel).ConfigureAwait(false);

        // Every version is kept, so the number is enough to see what changed.
        await transaction.Events.AddAsync("settings.applied", moment, new { version }, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "settings.applied", null, new { version }, cancel).ConfigureAwait(false);
        return version;
    }
}
