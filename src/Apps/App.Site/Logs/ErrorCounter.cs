namespace App.Site.Logs;

/// <summary>Counts the errors that the program wrote down, so that support sees which site needs a look.</summary>
internal sealed class ErrorCounter(TimeProvider time)
{
    /// <summary>More are not worth the memory.</summary>
    private const int Most = 1_000;

    private readonly Queue<DateTimeOffset> _errors = new();
    private readonly Lock _lock = new();

    public void Add()
    {
        lock (_lock)
        {
            _errors.Enqueue(time.GetUtcNow());
            if (_errors.Count > Most) _errors.Dequeue();
        }
    }

    /// <summary>How many there were in the last 24 hours, as far as the program ran.</summary>
    public int CountLastDay()
    {
        var before = time.GetUtcNow().AddDays(-1);
        lock (_lock)
        {
            while (_errors.TryPeek(out var oldest) && oldest <= before) _errors.Dequeue();
            return _errors.Count;
        }
    }
}
