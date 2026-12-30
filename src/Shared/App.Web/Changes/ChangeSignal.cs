using System.Collections.Concurrent;

namespace App.Web.Changes;

/// <summary>Wakes up everyone who waits for a change at a site.</summary>
internal sealed class ChangeSignal
{
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource> _waiting = new();

    /// <summary>Ends at the next change. Take it before reading, so that no change in between is missed.</summary>
    public Task NextAsync(Guid siteId) =>
        _waiting.GetOrAdd(siteId, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;

    /// <summary>Wakes up everyone, for something that is not about one site.</summary>
    public void AnnounceAll()
    {
        foreach (var siteId in _waiting.Keys) Announce(siteId);
    }

    public void Announce(Guid siteId)
    {
        if (_waiting.TryRemove(siteId, out var waiting)) waiting.SetResult();
    }
}
