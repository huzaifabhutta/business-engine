namespace App.Desk.Parts;

/// <summary>Something a person can do. A window shows it as a button with its key.</summary>
/// <param name="label">What it says.</param>
/// <param name="key">The key that does the same.</param>
/// <param name="run">Does it.</param>
/// <param name="canRun">Whether it is possible now. Without it, always.</param>
public sealed class DeskAction(string label, DeskKey key, Func<Task> run, Func<bool>? canRun = null)
{
    /// <summary>What it says.</summary>
    public string Label { get; } = label;

    /// <summary>The key that does the same.</summary>
    public DeskKey Key { get; } = key;

    /// <summary>Whether this is what people usually do next.</summary>
    public bool IsMain { get; init; }

    /// <summary>Whether it takes something away.</summary>
    public bool IsDanger { get; init; }

    /// <summary>Whether it is possible now.</summary>
    public bool IsEnabled => canRun?.Invoke() ?? true;

    internal Task RunAsync() => run();
}
