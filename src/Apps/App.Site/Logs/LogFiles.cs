using System.Globalization;
using System.Text;
using System.Threading.Channels;

namespace App.Site.Logs;

/// <summary>Writes lines to a new file each day, and deletes the old ones. A sale never waits for it.</summary>
internal sealed class LogFiles : IDisposable
{
    internal const long LargestFile = 20_000_000;
    internal const long LargestTotal = 500_000_000;
    internal const int DaysKept = 30;
    private const string DateFormat = "yyyy-MM-dd";
    private readonly Channel<string> _lines = Channel.CreateBounded<string>(new BoundedChannelOptions(10_000) { SingleReader = true });
    private readonly string _folder;
    private readonly TimeProvider _time;
    private readonly Task _writing;
    private long _lost;

    public LogFiles(string folder, TimeProvider time)
    {
        (_folder, _time) = (folder, time);
        _writing = Task.Run(WriteAllAsync);
    }

    /// <summary>Adds a line. If the disk cannot keep up, lines are lost and counted, because waiting would stop the sales.</summary>
    public void Add(string line)
    {
        if (!_lines.Writer.TryWrite(line)) Interlocked.Increment(ref _lost);
    }

    public void Dispose()
    {
        _lines.Writer.TryComplete();
        _writing.Wait(TimeSpan.FromSeconds(5));
    }

    /// <summary>Deletes files that are too old, and then the oldest ones until the rest is small enough.</summary>
    internal static void Clean(string folder, DateOnly today)
    {
        var total = 0L;
        foreach (var file in new DirectoryInfo(folder).GetFiles("*.log").OrderByDescending(f => f.Name, StringComparer.Ordinal))
        {
            if (!DateOnly.TryParseExact(file.Name[..Math.Min(DateFormat.Length, file.Name.Length)], DateFormat, out var date)) continue;
            total += file.Length;

            // The newest file can still grow.
            if (date <= today.AddDays(-DaysKept) || total > LargestTotal - LargestFile) file.Delete();
        }
    }

    private async Task WriteAllAsync()
    {
        while (await _lines.Reader.WaitToReadAsync().ConfigureAwait(false))
        {
            try
            {
                await WriteWaitingAsync().ConfigureAwait(false);
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                // A full disk must not stop the site. Health warnings about the disk are a matter of their own.
                Interlocked.Increment(ref _lost);
                await Task.Delay(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
            }
        }
    }

    private async Task WriteWaitingAsync()
    {
        Directory.CreateDirectory(_folder);
        var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        var file = FindFile(today);
        if (!File.Exists(file)) Clean(_folder, today);

        var stream = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        await using (writer.ConfigureAwait(false))
        {
            if (Interlocked.Exchange(ref _lost, 0) is > 0 and var lost)
                await writer.WriteLineAsync($"{{\"level\":\"Warning\",\"message\":\"{lost} lines were lost\"}}").ConfigureAwait(false);
            while (stream.Position < LargestFile && _lines.Reader.TryRead(out var line)) await writer.WriteLineAsync(line).ConfigureAwait(false);
        }
    }

    /// <summary>The first file of the day that still has room.</summary>
    private string FindFile(DateOnly today)
    {
        for (var number = 1; ; number++)
        {
            var file = new FileInfo(Path.Combine(_folder, string.Create(CultureInfo.InvariantCulture, $"{today:yyyy-MM-dd}-{number:000}.log")));
            if (!file.Exists || file.Length < LargestFile) return file.FullName;
        }
    }
}
