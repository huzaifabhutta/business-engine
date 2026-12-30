using App.Updates.Packages;
using App.Updates.Programs;

namespace App.Updates.Exchange;

/// <summary>
/// Puts a new version in the place of the current one, while the system does not run. The new version has to start once with the real records.
/// If it does not, or if the power fails, everything is as before.
/// </summary>
/// <param name="programs">Where the versions are.</param>
/// <param name="reader">Checks the update.</param>
/// <param name="data">The data folder.</param>
/// <param name="args">What to say to the system at each start.</param>
/// <param name="patience">How long the first start may take. Changing the structure of many records needs minutes.</param>
/// <param name="log">Gets a line of text when something happens.</param>
public sealed class UpdateExchange(ProgramFolder programs, PackageReader reader, string data, IReadOnlyList<string> args, TimeSpan patience, Action<string> log)
{
    /// <summary>What the system understands as "start without the outside world, look whether everything works, and end".</summary>
    public const string Trial = "--trial";

    /// <summary>The power can fail for reasons of its own. If it always does during the same update, that is the reason.</summary>
    internal const int MostCuts = 3;

    private readonly UpdateFolder _update = new(data);
    private readonly RecordsCopy _records = new(data);

    /// <summary>Goes back if the power failed during a trial.</summary>
    /// <exception cref="IOException">It is not possible now. The current version must not start before.</exception>
    internal void GoBackAfterCut()
    {
        var state = programs.Read();
        if (state.Trying is not { } version) return;
        string[] cuts = [.. state.Cuts, version];
        var isHopeless = cuts.Count(c => c == version) >= MostCuts;
        GoBack(state with { Cuts = cuts }, isHopeless ? version : null);
        log($"The computer stopped while version {version} was tried. Version {state.Current} is used again.");
    }

    /// <summary>Installs the update that was downloaded.</summary>
    /// <param name="stop">Stops the trial and goes back.</param>
    /// <returns>Whether the new version is the current one now.</returns>
    /// <exception cref="IOException">Something is wrong with the disk. The current version is still the same.</exception>
    internal async Task<bool> InstallAsync(CancellationToken stop)
    {
        var state = programs.Read();
        return Prepare(state) is { } version && await ExchangeAsync(state, version, stop).ConfigureAwait(false);
    }

    /// <summary>Uses a version that Setup.exe has put beside the others. Somebody wants it now, so it does not matter whether it failed before.</summary>
    /// <param name="version">The version.</param>
    /// <param name="stop">Stops the trial and goes back.</param>
    /// <returns>Whether it is the current one now.</returns>
    /// <exception cref="IOException">Something is wrong with the disk, or the system still runs. The current version is still the same.</exception>
    public async Task<bool> UseAsync(string version, CancellationToken stop)
    {
        GoBackAfterCut();
        var state = programs.Read();
        if (state.Current == version)
        {
            programs.Write(state);
            return true;
        }

        if (Version.Parse(version) > Version.Parse(state.Current)) return await ExchangeAsync(state, version, stop).ConfigureAwait(false);
        log($"Version {version} is older than {state.Current}, which is used here.");
        return false;
    }

    private async Task<bool> ExchangeAsync(ProgramState state, string version, CancellationToken stop)
    {
        _records.Make();
        state = state with { Trying = version };
        programs.Write(state);
        log($"Version {version} is tried.");
        var problem = await TryAsync(version, stop).ConfigureAwait(false);
        if (problem is not null)
        {
            GoBack(state, stop.IsCancellationRequested ? null : version);
            log($"Version {version} {problem}. Version {state.Current} is used again.");
            return false;
        }

        programs.Write(new ProgramState(version) { Previous = state.Current, Failed = [.. state.Failed.Where(v => v != version)] });
        _records.Remove();
        _update.Clear();
        programs.RemoveOthers(version, state.Current);
        log($"Version {version} is used from now on.");
        return true;
    }

    /// <summary>Checks and unpacks the update.</summary>
    /// <returns>Its version, or null if there is nothing to install.</returns>
    private string? Prepare(ProgramState state)
    {
        string? claimed = null;
        try
        {
            if (_update.Find() is not { } found) return null;
            claimed = found.Package.ReadUnchecked().Version;
            var version = reader.Check(found.Package, state.Current).Version;
            if (state.Failed.Contains(version)) throw new PackageException($"Version {version} did not start on this computer before.");

            // From here on, only the file can be wrong. It is downloaded again.
            claimed = null;
            programs.Add(version, folder => reader.Unpack(found.Package, found.File, state.Current, folder));
            return version;
        }
        catch (PackageException problem)
        {
            log(problem.Message);

            // Otherwise it would be downloaded and refused each night.
            if (claimed is not null && !state.Failed.Contains(claimed)) programs.Write(state with { Failed = [.. state.Failed, claimed] });
            _update.Clear();
            return null;
        }
    }

    /// <summary>Lets a version start once.</summary>
    /// <returns>What went wrong, or null.</returns>
    private async Task<string?> TryAsync(string version, CancellationToken stop)
    {
        using var late = new CancellationTokenSource(patience);
        using var end = CancellationTokenSource.CreateLinkedTokenSource(late.Token, stop);
        try
        {
            using var site = SiteProcess.Start(programs.ProgramOf(version), [Trial, .. args]);
            try
            {
                return await site.WaitAsync(end.Token).ConfigureAwait(false) is var code and not SiteExit.Done ? $"ended with {code}" : null;
            }
            catch (OperationCanceledException)
            {
                await site.StopAsync(TimeSpan.Zero).ConfigureAwait(false);
                return stop.IsCancellationRequested ? "was interrupted" : "did not start in time";
            }
        }
        catch (IOException problem)
        {
            return $"did not start ({problem.Message})";
        }
    }

    /// <summary>The note is changed last. Until then, the next start does all of this again.</summary>
    private void GoBack(ProgramState state, string? failed)
    {
        _records.PutBack();
        programs.Write(state with { Trying = null, Failed = failed is null ? state.Failed : [.. state.Failed, failed] });
        _records.Remove();
        if (failed is not null) _update.Clear();
    }
}
