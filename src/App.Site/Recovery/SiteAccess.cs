using System.Globalization;
using System.Security.Cryptography;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Modules;
using Engine.Runtime.Recovery;
using Engine.Runtime.Security;
using Engine.Storage;

namespace App.Site.Recovery;

/// <summary>Lets an owner in again who sits at the computer with the records.</summary>
internal static class SiteAccess
{
    /// <summary>Renews the access of a site while the program is stopped.</summary>
    /// <param name="options">Which site node.</param>
    /// <param name="station">The counter.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>What to tell the person.</returns>
    /// <exception cref="IOException">It did not work, and the message says why.</exception>
    public static async Task<NewAccess> RunAsync(SiteNodeOptions options, string station, CancellationToken cancel)
    {
        using var folder = DataFolder.Open(options.DataFolder, options.Protection);
        if (!File.Exists(folder.Database)) throw new IOException($"There are no records in {options.DataFolder}.");
        using var file = new OpenedFile(folder.Database);
        var ids = new SystemIdSource(options.Time);
        var nodeId = folder.ReadNodeId(ids);
        if (await SqliteDatabase.FindDamageAsync(file.Source, cancel).ConfigureAwait(false) is { } damage) throw new IOException($"The database is damaged: {damage}");
        var modules = new ModuleHost(options.Modules);
        var database = new SqliteDatabase(file.Source, nodeId, options.Time, ids);
        await database.PrepareAsync(modules.Structures, cancel).ConfigureAwait(false);
        var site = await database.FindSiteAsync(cancel).ConfigureAwait(false) ?? throw new IOException("No site was set up here yet.");
        var context = new CommandContext(Guid.NewGuid(), site.BusinessId, site.SiteId, nodeId, Guid.Empty, options.Time.GetUtcNow());
        try
        {
            return await RenewAsync(SiteEngine.Create(database, options, modules, new Logs.LoggedNotices(null)), context, station, options.Address, cancel).ConfigureAwait(false);
        }
        catch (RefusedException refusal)
        {
            throw new IOException(refusal.Message, refusal);
        }
        catch (CommandRefusedException refusal)
        {
            throw new IOException(refusal.Message, refusal);
        }
    }

    /// <summary>Makes a new key and a new PIN. They are only shown once.</summary>
    internal static async Task<NewAccess> RenewAsync(IEngine engine, CommandContext context, string? station, string address, CancellationToken cancel)
    {
        var key = LongSecret.Create(new SystemSecretSource());
        var pin = RandomNumberGenerator.GetInt32(10_000_000, 100_000_000).ToString(CultureInfo.InvariantCulture);
        var renewed = await engine.ExecuteAsync(new RenewAccess(station, key, new SecretText(pin)), context, cancel).ConfigureAwait(false);

        // Pages only accept such a link from the computer itself. Otherwise someone could send one that connects a tablet to their own key.
        var link = $"http://127.0.0.1:{new Uri(address.Replace("*", "localhost", StringComparison.Ordinal).Replace("+", "localhost", StringComparison.Ordinal)).Port}/#/connect/{renewed.DeviceId}/{key.Reveal()}";
        return new NewAccess(renewed.StationCode, renewed.OwnerName, new SecretText(pin), new SecretText(link));
    }
}

/// <summary>How the owner gets in.</summary>
/// <param name="StationCode">The counter that the link connects.</param>
/// <param name="OwnerName">Whose PIN it is.</param>
/// <param name="Pin">The new PIN.</param>
/// <param name="Link">What to open once in the browser of this computer.</param>
internal sealed record NewAccess(string StationCode, string OwnerName, SecretText Pin, SecretText Link);
