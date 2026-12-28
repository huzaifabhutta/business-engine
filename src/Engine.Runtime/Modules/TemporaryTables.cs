using Engine.Contracts.Modules;

namespace Engine.Runtime.Modules;

/// <summary>Lets a module use its tables only during its turn, and one question at a time.</summary>
/// <param name="tables">The tables.</param>
internal sealed class TemporaryTables(IModuleTables tables) : IModuleTables, IAsyncDisposable
{
    private readonly SemaphoreSlim _turn = new(1, 1);

    public Task<int> ExecuteAsync(string sql, CancellationToken cancel, params (string Name, object? Value)[] values) =>
        UseAsync(() => tables.ExecuteAsync(sql, cancel, values), cancel);

    public Task<IReadOnlyList<T>> QueryAsync<T>(
        string sql, Func<IModuleRow, T> read, CancellationToken cancel, params (string Name, object? Value)[] values) =>
        UseAsync(() => tables.QueryAsync(sql, read, cancel, values), cancel);

    /// <summary>Waits for the question that is being answered. Any later one fails, because the turn is gone.</summary>
    /// <returns>A task that ends when the module can no longer reach the database.</returns>
    public async ValueTask DisposeAsync()
    {
        await _turn.WaitAsync().ConfigureAwait(false);
        _turn.Dispose();
    }

    private async Task<T> UseAsync<T>(Func<Task<T>> use, CancellationToken cancel)
    {
        await _turn.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            return await use().ConfigureAwait(false);
        }
        finally
        {
            _turn.Release();
        }
    }
}
