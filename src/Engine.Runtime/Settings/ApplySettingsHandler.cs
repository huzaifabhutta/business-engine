using Engine.Contracts.Commands;
using Engine.Runtime.Commands;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Carries out <see cref="ApplySettings"/>.</summary>
public sealed class ApplySettingsHandler : CommandHandler<ApplySettings, int>
{
    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(
        ApplySettings command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        command.Settings.Check();
        var version = await transaction.Settings.AddAsync(command.Settings, cancel).ConfigureAwait(false);

        // Every version is kept, so the number is enough to see what changed.
        await transaction.Audit.AddAsync(context, "settings.applied", null, new { version }, cancel).ConfigureAwait(false);
        return version;
    }
}
