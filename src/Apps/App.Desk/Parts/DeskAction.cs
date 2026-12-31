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

    /// <summary>Whether it takes money.</summary>
    public bool IsPay { get; init; }

    /// <summary>Whether it is about the chosen row of a list, and stands below that row.</summary>
    public bool IsForRow { get; init; }

    /// <summary>Whether only its key is needed, because something else on the screen does the same when it is pressed.</summary>
    public bool IsKeyOnly { get; init; }

    /// <summary>Whether it goes to a page, and does nothing else.</summary>
    public bool IsPage { get; init; }

    /// <summary>Whether it stands in the list under the name of the person, because nobody needs it all day. Its key works everywhere.</summary>
    public bool IsUnderName { get; init; }

    /// <summary>Whether its page is open.</summary>
    public bool IsCurrent => IsOpen?.Invoke() == true;

    /// <summary>How many wait on its page, or null if there is nothing to count.</summary>
    public int? Count => Counted?.Invoke();

    /// <summary>Finds out whether its page is open.</summary>
    internal Func<bool>? IsOpen { get; init; }

    /// <summary>Counts what waits on its page.</summary>
    internal Func<int>? Counted { get; init; }

    /// <summary>Whether it takes something away.</summary>
    public bool IsDanger { get; init; }

    /// <summary>Whether it is possible now.</summary>
    public bool IsEnabled => canRun?.Invoke() ?? true;

    internal Task RunAsync() => run();
}
