using System.Diagnostics;

namespace App.Updates.Programs;

/// <summary>
/// The system as a program of its own. It ends when its input ends, so it never stays behind alone, even if somebody kills the launcher.
/// </summary>
internal sealed class SiteProcess : IDisposable
{
    private readonly Process _process;
    private readonly Lock _speaking = new();
    private volatile string? _problem;

    private SiteProcess(Process process) => _process = process;

    /// <summary>Its number in the list of Windows.</summary>
    public int Id => _process.Id;

    /// <summary>The last problem that it wrote down, if it was started beside another one.</summary>
    public string? LastProblem => _problem;

    /// <summary>Starts a program without a window.</summary>
    /// <exception cref="IOException">Windows did not start it.</exception>
    public static SiteProcess Start(string program, IEnumerable<string> args) => Start(CreateStart(program, args));

    /// <summary>Starts a program beside the one that matters. The computer serves it last, and the two can talk to each other.</summary>
    /// <exception cref="IOException">Windows did not start it.</exception>
    public static SiteProcess StartBeside(string program, IEnumerable<string> args)
    {
        var start = CreateStart(program, args);
        (start.RedirectStandardOutput, start.RedirectStandardError) = (true, true);
        var started = Start(start);
        started._process.ErrorDataReceived += (_, e) => started._problem = string.IsNullOrWhiteSpace(e.Data) ? started._problem : e.Data;
        started._process.BeginErrorReadLine();
        started.StandBack();
        return started;
    }

    /// <summary>Waits until it ends by itself.</summary>
    /// <returns>What it said at the end.</returns>
    public async Task<int> WaitAsync(CancellationToken cancel)
    {
        await _process.WaitForExitAsync(cancel).ConfigureAwait(false);
        return _process.ExitCode;
    }

    /// <summary>Waits for its next line, or null if it says nothing more.</summary>
    public async Task<string?> HearAsync(CancellationToken cancel) => await _process.StandardOutput.ReadLineAsync(cancel).ConfigureAwait(false);

    /// <summary>Tells it one line. Nothing happens if it has ended.</summary>
    public void Say(string line)
    {
        try
        {
            // Two lines at the same moment would mix.
            lock (_speaking)
            {
                _process.StandardInput.WriteLine(line);
                _process.StandardInput.Flush();
            }
        }
        catch (Exception problem) when (problem is IOException or InvalidOperationException)
        {
            // Whoever waits for its end hears of it there.
        }
    }

    /// <summary>Asks it to end, and ends it if it does not. The records survive that as they survive a power cut.</summary>
    /// <returns>Whether it ended by itself.</returns>
    public async Task<bool> StopAsync(TimeSpan patience)
    {
        using var late = new CancellationTokenSource(patience);
        try
        {
            CloseInput();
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

    private static ProcessStartInfo CreateStart(string program, IEnumerable<string> args) =>
        new(program, args) { RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(program)! };

    private static SiteProcess Start(ProcessStartInfo start)
    {
        try
        {
            return new SiteProcess(Process.Start(start)!);
        }
        catch (System.ComponentModel.Win32Exception problem)
        {
            throw new IOException($"{start.FileName} cannot be started. {problem.Message}", problem);
        }
    }

    private void CloseInput()
    {
        try
        {
            _process.StandardInput.Close();
        }
        catch (IOException)
        {
            // It crashed before it read everything.
        }
    }

    private void StandBack()
    {
        try
        {
            _process.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception problem) when (problem is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // It has ended already, or this computer does not allow it.
        }
    }
}
