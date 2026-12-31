using System.Net.Sockets;
using System.Reflection;
using App.Updates.Programs;

namespace App.Site.Practice;

/// <summary>The program of the sandbox, as the real server sees it. If it crashes or hangs, selling goes on.</summary>
internal sealed class SandboxServer : IDisposable
{
    /// <summary>One slow answer is no reason to end it.</summary>
    private const int MostMisses = 3;

    private readonly SiteProcess _process;
    private readonly SandboxTimes _times;
    private readonly HttpClient _http;

    private SandboxServer(SiteProcess process, SandboxTimes times, Uri address)
    {
        (_process, _times, Address) = (process, times, address);
        _http = new HttpClient { BaseAddress = address, Timeout = times.Look };
    }

    /// <summary>Where it listens for this computer.</summary>
    public Uri Address { get; }

    /// <summary>Its number in the list of Windows.</summary>
    public int ProcessId => _process.Id;

    /// <summary>What to start: this same program once more.</summary>
    public static IReadOnlyList<string> OwnProgram =>
        Environment.ProcessPath is { } path && Path.GetFileNameWithoutExtension(path) != "dotnet" ? [path] : [Environment.ProcessPath!, Assembly.GetEntryAssembly()!.Location];

    /// <summary>Starts it and waits until people can work with it.</summary>
    /// <param name="options">The options of the real server.</param>
    /// <param name="port">Where the real one listens.</param>
    /// <param name="networks">Where other devices reach the real one, and so this one too.</param>
    /// <param name="cancel">Stops the start.</param>
    /// <exception cref="IOException">It cannot start. The message says why.</exception>
    public static async Task<SandboxServer> StartAsync(SiteNodeOptions options, int port, IReadOnlyList<string> networks, CancellationToken cancel)
    {
        var process = SiteProcess.StartBeside(options.SandboxProgram[0], [
            .. options.SandboxProgram.Skip(1), SiteSupervisor.UntilInputEnds, SandboxLines.Beside, $"{port}",
            "--data", options.DataFolder, "--address", $"http://127.0.0.1:{options.TestPort(port)}"]);
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(options.SandboxTimes.Start);
            Uri? address = null;
            while (await process.HearAsync(limit.Token).ConfigureAwait(false) is { } line)
            {
                if (line == SandboxLines.Opened && address is not null) return new SandboxServer(process, options.SandboxTimes, address);
                if (!line.StartsWith(SandboxLines.Ready, StringComparison.Ordinal)) continue;
                address = new Uri(line[SandboxLines.Ready.Length..]);

                // It is open only when tablets reach it too.
                process.Say(DescribeNetworks(networks));
            }

            await process.WaitAsync(limit.Token).ConfigureAwait(false);
            throw new IOException($"The sandbox did not start. {process.LastProblem}");
        }
        catch (Exception problem)
        {
            await process.StopAsync(TimeSpan.Zero).ConfigureAwait(false);
            process.Dispose();
            if (problem is OperationCanceledException && !cancel.IsCancellationRequested) throw new IOException("The sandbox did not start in time.", problem);
            throw;
        }
    }

    /// <summary>Tells it where other devices may connect now.</summary>
    public void Share(IReadOnlyList<string> networks) => Say(DescribeNetworks(networks));

    /// <summary>Tells it something. If it does not listen any more, whoever watches it finds out.</summary>
    /// <param name="line">One of <see cref="SandboxLines"/>.</param>
    public void Say(string line) => _process.Say(line);

    /// <summary>Ends when it has crashed, or when it does not answer any more.</summary>
    /// <param name="cancel">Stops watching.</param>
    /// <returns>What happened.</returns>
    public async Task<string> WatchAsync(CancellationToken cancel)
    {
        var ended = _process.WaitAsync(cancel);
        for (var misses = 0; misses < MostMisses; misses = await AnswersAsync(cancel).ConfigureAwait(false) ? 0 : misses + 1)
        {
            if (await Task.WhenAny(ended, Task.Delay(_times.Look, cancel)).ConfigureAwait(false) == ended)
                return $"It ended with {await ended.ConfigureAwait(false)}. {_process.LastProblem}";
            cancel.ThrowIfCancellationRequested();
        }

        return "It does not answer.";
    }

    /// <summary>Ends it, by force if it takes too long.</summary>
    /// <returns>Whether it ended by itself.</returns>
    public Task<bool> StopAsync() => _process.StopAsync(_times.Stop);

    /// <inheritdoc/>
    public void Dispose()
    {
        _process.Dispose();
        _http.Dispose();
    }

    private static string DescribeNetworks(IReadOnlyList<string> networks) => $"{SandboxLines.Networks}{string.Join(' ', networks)}";

    private async Task<bool> AnswersAsync(CancellationToken cancel)
    {
        try
        {
            using var answer = await _http.GetAsync(new Uri("/v1/health", UriKind.Relative), cancel).ConfigureAwait(false);
            return answer.IsSuccessStatusCode;
        }
        catch (Exception problem) when (problem is HttpRequestException or SocketException or OperationCanceledException && !cancel.IsCancellationRequested)
        {
            return false;
        }
    }
}
