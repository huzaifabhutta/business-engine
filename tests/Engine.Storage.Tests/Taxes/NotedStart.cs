using Engine.Runtime.Settings;
using Engine.Runtime.Taxes;

namespace Engine.Storage.Tests.Taxes;

/// <summary>Notes that a site may go live. The program of a site makes its real database, and has its own tests for that.</summary>
internal sealed class NotedStart : ILiveStart
{
    /// <summary>The connection of the real database, or null if nobody went live.</summary>
    public TaxSubmission? Connection { get; private set; }

    public Task PrepareAsync(TaxSubmission connection, SiteMoment moment, CancellationToken cancel)
    {
        Connection = connection;
        return Task.CompletedTask;
    }
}
