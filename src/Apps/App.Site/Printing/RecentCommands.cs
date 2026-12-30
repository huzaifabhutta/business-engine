namespace App.Site.Printing;

/// <summary>Remembers the latest commands, so that one that arrives twice prints only once.</summary>
internal sealed class RecentCommands
{
    /// <summary>Nobody sends a command again after so many others.</summary>
    private const int Most = 1_000;

    private readonly Lock _guard = new();
    private readonly HashSet<Guid> _known = [];
    private readonly Queue<Guid> _order = new();

    /// <summary>Remembers a command.</summary>
    /// <returns>False if it was already known.</returns>
    public bool Add(Guid commandId)
    {
        lock (_guard)
        {
            if (!_known.Add(commandId)) return false;
            _order.Enqueue(commandId);
            if (_order.Count > Most) _known.Remove(_order.Dequeue());
            return true;
        }
    }
}
