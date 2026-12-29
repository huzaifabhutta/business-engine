using System.Diagnostics;

namespace App.Updates.Programs;

/// <summary>
/// The system as a program of its own. It ends when its input ends, so it never stays behind alone, even if somebody kills the launcher.
/// </summary>
internal sealed class SiteProcess : IDisposable
{
    private readonly Process _process;

    private SiteProcess(Process process) => _process = process;

    /// <summary>Starts a program without a window.</summary>
    /// <exception cref="IOException">Windows did not start it.</exception>
    public static SiteProcess Start(string program, IEnumerable<string> args)
    {
        var start = new ProcessStartInfo(program, args) { RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(program)! };
        try
        {
            return new SiteProcess(Process.Start(start)!);
        }
        catch (System.ComponentModel.Win32Exception problem)
        {
            throw new IOException($"{program} cannot be started. {problem.Message}", problem);
        }
    }

    /// <summary>Waits until it ends by itself.</summary>
    /// <returns>What it said at the end.</returns>
    public async Task<int> WaitAsync(CancellationToken cancel)
    {
        await _process.WaitForExitAsync(cancel).ConfigureAwait(false);
        return _process.ExitCode;
    }

    /// <summary>Asks it to end, and ends it if it does not. The records survive that as they survive a power cut.</summary>
    /// <returns>Whether it ended by itself.</returns>
    public async Task<bool> StopAsync(TimeSpan patience)
    {
        using var late = new CancellationTokenSource(patience);
        try
        {
            _process.StandardInput.Close();
            await _process.WaitForExitAsync(late.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            _process.Kill(entireProcessTree: true);
            await _process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            return false;
        }
    }

    public void Dispose() => _process.Dispose();
}
