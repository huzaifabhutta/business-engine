namespace App.Windows.Running;

/// <summary>One person opens the app once. Whoever starts it again gets the window that is already there.</summary>
internal sealed class OnlyOne : IDisposable
{
    private readonly EventWaitHandle _call;
    private RegisteredWaitHandle? _wait;

    /// <param name="name">Tells apps apart that may run beside each other, such as the demonstration.</param>
    public OnlyOne(string name)
    {
        _call = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, $@"Local\{name}", out var isFirst);
        IsFirst = isFirst;
    }

    /// <summary>Whether no other one runs.</summary>
    public bool IsFirst { get; }

    /// <summary>Asks the first one to show itself.</summary>
    public void CallFirst() => _call.Set();

    /// <summary>Hears when someone starts the app again.</summary>
    public void WhenCalled(Action show) => _wait = ThreadPool.RegisterWaitForSingleObject(_call, (_, _) => show(), null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        _wait?.Unregister(null);
        _call.Dispose();
    }
}
