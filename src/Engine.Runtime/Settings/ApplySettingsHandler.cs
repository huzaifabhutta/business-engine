using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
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

        // An authority gives different numbers for testing and for real sales, so this one must be a mistake.
        if (command.Settings.Submission is { } submission
            && await transaction.Tax.FindUsedInOtherModeAsync(submission.Registrations.Values, submission.Mode == OperatingMode.Test, cancel).ConfigureAwait(false) is { } used)
        {
            throw new RefusedException("settings.tax-registration-used", $"The number {used} was already used {(submission.Mode == OperatingMode.Test ? "for real sales" : "for testing")}.");
        }

        // Otherwise they would be saved without having any effect.
        if (await transaction.Tax.HasConnectionAsync(cancel).ConfigureAwait(false)
            && (command.Settings.Mode != moment.Settings.Mode || !(command.Settings.Submission?.IsSameAs(moment.Settings.Submission) ?? moment.Settings.Submission is null)))
        {
            throw new RefusedException("settings.tax-connection-separate", "The connection to the tax authority is entered at the site itself.");
        }

        // Test sales and real ones never stand in the same database.
        if (command.Settings.Mode != moment.Settings.Mode)
            throw new RefusedException("settings.mode-fixed", "A site cannot change between testing and real sales. An owner goes live at the main computer.");

        // Someone else may have no PIN yet. Then nobody could sign in as an owner any more.
        if (!command.Settings.IsOwner(moment.Operator.UserId))
            throw new RefusedException("settings.own-role", "You cannot take away your own role as an owner.");

        return await SettingsChange.ApplyAsync(command.Settings, "settings.applied", null, moment, transaction, cancel).ConfigureAwait(false);
    }
}
