using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Json;
using Engine.Runtime.Modules;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Carries out <see cref="ReceiveSettings"/>. The result tells whether the site has a newer version than before.</summary>
/// <param name="time">The clock.</param>
/// <param name="modules">The modules of this program.</param>
public sealed class ReceiveSettingsHandler(TimeProvider time, ModuleHost modules) : OpenCommandHandler<ReceiveSettings, bool>
{
    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(
        ReceiveSettings command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var download = command.Download;
        var old = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false);
        var before = await transaction.Settings.ReplaceAsync(download, cancel).ConfigureAwait(false);

        // Every command reads these. If they did not work here, nobody could sell any more.
        var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
            ?? throw new RefusedException("settings.missing", "The cloud has no settings for this site.");
        settings.Check();
        _ = modules.For(settings);
        if (old is not null) await SettingsChange.EndSessionsAsync(old, settings, transaction, cancel).ConfigureAwait(false);

        await transaction.Audit.AddAsync(context, "settings.received", null, new { before, download.Version, download.IsComplete }, cancel).ConfigureAwait(false);
        if (download.Version == before) return false;

        var date = await SiteMoment.FindDateAsync(settings, time.GetUtcNow(), transaction, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync(
            new NewEvent("settings.received", 1, date, JsonSerializer.Serialize(new { version = download.Version }, EngineJson.Options)), cancel)
            .ConfigureAwait(false);
        return true;
    }
}
