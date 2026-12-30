namespace Engine.Runtime.Modules;

/// <summary>The time in which a module may use the database, and one question at a time.</summary>
internal sealed class ModuleTurn : IAsyncDisposable
{
    private readonly SemaphoreSlim _question = new(1, 1);

    public async Task<T> UseAsync<T>(Func<Task<T>> use, CancellationToken cancel)
    {
        await _question.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            return await use().ConfigureAwait(false);
        }
        finally
        {
            _question.Release();
        }
    }

    /// <summary>Waits for the question that is being answered. Any later one fails, because the turn is gone.</summary>
    /// <returns>A task that ends when the module can no longer reach the database.</returns>
    public async ValueTask DisposeAsync()
    {
        await _question.WaitAsync().ConfigureAwait(false);
        _question.Dispose();
    }
}
