using System.Security.Cryptography;
using App.Updates;
using App.Updates.Exchange;
using App.Updates.Packages;
using App.Updates.Programs;
using Engine.Contracts.Security;
using Engine.Storage;
using Engine.Storage.Sync;
using Engine.Sync;
using Microsoft.Extensions.Logging;

namespace App.Site.Updates;

/// <summary>Gets new versions from the cloud in the background, so that they are ready when nobody works.</summary>
internal sealed partial class UpdateDownload : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly SiteNodeOptions _options;
    private readonly UpdateFolder _updates;
    private readonly ILogger _log;
    private readonly Task _work;

    /// <summary>Starts at once.</summary>
    /// <param name="database">The database of the site.</param>
    /// <param name="options">Where the cloud and the programs are.</param>
    /// <param name="nodeId">The ID of this computer.</param>
    /// <param name="key">The key of the site.</param>
    /// <param name="log">For support.</param>
    public UpdateDownload(SqliteDatabase database, SiteNodeOptions options, Guid nodeId, SecretText key, ILogger<UpdateDownload> log)
    {
        (_options, _updates, _log) = (options, new UpdateFolder(options.DataFolder), log);
        _work = Task.Run(() => RunAsync(database, options.Cloud!, options.Programs!, nodeId, key));
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _work.ConfigureAwait(false);
        _stop.Dispose();
    }

    /// <summary>Asks the cloud once, and gets what it offers.</summary>
    /// <param name="cloud">The cloud.</param>
    /// <param name="programs">The versions that are installed.</param>
    /// <param name="cancel">Stops the download. The next one goes on from there.</param>
    /// <exception cref="PackageException">The cloud sent something else.</exception>
    private async Task GetAsync(CloudConnection cloud, ProgramFolder programs, CancellationToken cancel)
    {
        var state = programs.Read();
        var text = await cloud.FindUpdateAsync(ThisProgram.Name, _options.ComputerKind, cancel).ConfigureAwait(false);
        var package = text is null ? null : SignedPackage.Parse(text);
        var info = package?.ReadUnchecked();
        if (info is null || Version.Parse(info.Version) <= Version.Parse(state.Current) || state.Failed.Contains(info.Version))
        {
            // Our support may have taken back what is already here.
            _updates.Clear();
            return;
        }

        if (HasReady(package!)) return;

        // The name holds the fingerprint, so a download never goes on with the beginning of another file.
        var part = Path.Combine(_updates.Path, $"{info.Sha256}.part");
        if (!File.Exists(part)) _updates.Clear();
        Directory.CreateDirectory(_updates.Path);
        await DownloadAsync(cloud, info, part, cancel).ConfigureAwait(false);
        using (var stream = File.OpenRead(part))
        {
            if (Convert.ToHexString(await SHA256.HashDataAsync(stream, cancel).ConfigureAwait(false)) != info.Sha256)
            {
                stream.Close();
                _updates.Clear();
                throw new PackageException("The download is damaged. It begins again.");
            }
        }

        // The signed text comes last. Only then is there an update.
        File.Move(part, Path.Combine(_updates.Path, info.FileName()), overwrite: true);
        SafeFile.Write(Path.Combine(_updates.Path, Path.ChangeExtension(info.FileName(), ".json")), package!.Write());
        LogReady(_log, info.Version);
    }

    private async Task DownloadAsync(CloudConnection cloud, PackageInfo info, string part, CancellationToken cancel)
    {
        var file = new FileStream(part, FileMode.OpenOrCreate, FileAccess.Write);
        await using (file.ConfigureAwait(false))
        {
            if (file.Length > info.Size) file.SetLength(0);
            file.Seek(0, SeekOrigin.End);
            if (file.Position < info.Size) await cloud.DownloadUpdateAsync(ThisProgram.Name, _options.ComputerKind, info.Version, file, cancel).ConfigureAwait(false);
        }
    }

    private bool HasReady(SignedPackage package)
    {
        try
        {
            return _updates.Find() is { } ready && ready.Package == package && File.Exists(ready.File);
        }
        catch (PackageException)
        {
            return false;
        }
    }

    private async Task RunAsync(SqliteDatabase database, Uri address, ProgramFolder programs, Guid nodeId, SecretText key)
    {
        try
        {
            (Guid BusinessId, Guid SiteId)? site;
            while ((site = await database.FindSiteAsync(_stop.Token).ConfigureAwait(false)) is null) await Task.Delay(_options.UpdateTimes.Pause, _stop.Token).ConfigureAwait(false);
            using var cloud = new CloudConnection(address, new SyncIdentity(site.Value.BusinessId, site.Value.SiteId, nodeId, key));
            while (true)
            {
                var isDone = await TryAsync(cloud, programs).ConfigureAwait(false);

                // Not all sites at the same moment, for example after the cloud was away.
                var pause = isDone ? _options.UpdateTimes.Ask : _options.UpdateTimes.Again;
                await Task.Delay(pause * RandomNumberGenerator.GetInt32(50, 101) / 100, _stop.Token).ConfigureAwait(false);
            }
        }
        catch (Exception) when (_stop.IsCancellationRequested)
        {
            // The program stops. What was downloaded stays.
            // Something else can go wrong in the same moment, and must not keep the rest from stopping.
        }
    }

    private async Task<bool> TryAsync(CloudConnection cloud, ProgramFolder programs)
    {
        try
        {
            await GetAsync(cloud, programs, _stop.Token).ConfigureAwait(false);
            return true;
        }
        catch (Exception problem) when (!_stop.IsCancellationRequested)
        {
            LogProblem(_log, problem.Message);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Version {Version} is downloaded. It is installed when nobody works.")]
    private static partial void LogReady(ILogger log, string version);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Looking for a new version does not work now. {Reason}")]
    private static partial void LogProblem(ILogger log, string reason);
}
