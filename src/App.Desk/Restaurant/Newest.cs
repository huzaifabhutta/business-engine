namespace App.Desk.Restaurant;

/// <summary>Answers can overtake each other. One that was asked for earlier must not replace a newer one.</summary>
/// <param name="ask">Asks the site.</param>
/// <param name="use">Takes the answer.</param>
internal sealed class Newest<T>(Func<Task<T>> ask, Action<T> use)
{
    private int _asked;
    private int _used;

    public async Task ReadAsync()
    {
        var turn = ++_asked;
        var answer = await ask().ConfigureAwait(true);
        if (turn < _used) return;
        _used = turn;
        use(answer);
    }
}
