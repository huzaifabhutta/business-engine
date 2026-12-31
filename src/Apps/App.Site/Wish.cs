using System.Threading.Channels;

namespace App.Site;

/// <summary>Somebody does not want to wait for what happens by itself later, such as the backup of the night.</summary>
internal sealed class Wish
{
    private readonly Channel<bool> _wishes = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    /// <summary>Asks for one. Asking again before it is made still makes only one.</summary>
    public void Add() => _wishes.Writer.TryWrite(true);

    /// <summary>Waits for somebody who asks.</summary>
    /// <param name="longest">The longest time.</param>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>False if nobody asked in that time.</returns>
    public async Task<bool> WaitAsync(TimeSpan longest, CancellationToken cancel)
    {
        using var end = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var asked = _wishes.Reader.WaitToReadAsync(end.Token).AsTask();
        await Task.WhenAny(asked, Task.Delay(longest, end.Token)).ConfigureAwait(false);
        await end.CancelAsync().ConfigureAwait(false);
        cancel.ThrowIfCancellationRequested();
        return _wishes.Reader.TryRead(out _);
    }
}
