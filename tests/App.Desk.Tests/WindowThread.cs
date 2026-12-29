using System.Collections.Concurrent;

namespace App.Desk.Tests;

/// <summary>One thread that does everything, as a window has.</summary>
internal sealed class WindowThread : SynchronizationContext, IDisposable
{
    private readonly BlockingCollection<(SendOrPostCallback Run, object? State)> _work = [];
    private readonly Thread _thread;

    public WindowThread()
    {
        _thread = new Thread(() =>
        {
            SetSynchronizationContext(this);
            foreach (var (run, state) in _work.GetConsumingEnumerable()) run(state);
        })
        { IsBackground = true, Name = "Window" };
        _thread.Start();
    }

    public override void Post(SendOrPostCallback d, object? state) => _work.Add((d, state));

    public override void Send(SendOrPostCallback d, object? state) => throw new NotSupportedException("A window never waits for itself.");

    public Task<T> DoAsync<T>(Func<Task<T>> run)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(
            async _ =>
            {
                try
                {
                    done.SetResult(await run());
                }
                catch (Exception problem)
                {
                    done.SetException(problem);
                }
            },
            null);
        return done.Task;
    }

    public Task<T> DoAsync<T>(Func<T> run) => DoAsync(() => Task.FromResult(run()));

    public void Dispose()
    {
        _work.CompleteAdding();
        _thread.Join(TimeSpan.FromSeconds(5));
        _work.Dispose();
    }
}
