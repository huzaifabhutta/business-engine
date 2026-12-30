using App.Site.Logs;
using Microsoft.Extensions.Logging;

namespace App.Desk;

/// <summary>Writes down the faults of the app, so that support can find them. It keeps the same number of days as the site.</summary>
/// <param name="folder">Where the files are.</param>
/// <param name="time">The clock.</param>
public sealed class FaultLog(string folder, TimeProvider time) : IDisposable
{
    private readonly LogFiles _files = new(folder, time);

    /// <summary>Writes one down.</summary>
    /// <param name="fault">What happened.</param>
    public void Write(Exception fault)
    {
        ArgumentNullException.ThrowIfNull(fault);
        _files.Add(LogLine.Create(time.GetUtcNow(), LogLevel.Error, nameof(Desk), fault.Message, new Dictionary<string, object?>(), fault));
    }

    /// <summary>Reads the faults for support.</summary>
    /// <param name="since">The oldest moment.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The newest first.</returns>
    public IReadOnlyList<ReportedFault> Read(DateTimeOffset since, CancellationToken cancel) => FaultReader.Read(folder, since, cancel);

    /// <inheritdoc/>
    public void Dispose() => _files.Dispose();
}
