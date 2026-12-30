namespace App.Desk.Parts;

/// <summary>A part of a screen that keys can work on, one at a time.</summary>
/// <param name="label">What it is called.</param>
public abstract class Part(string label) : Observable
{
    private bool _isActive;

    /// <summary>What it is called.</summary>
    public string Label { get; } = label;

    /// <summary>Whether keys work on this part now.</summary>
    public bool IsActive
    {
        get => _isActive;
        internal set => Set(ref _isActive, value);
    }

    /// <summary>Whether it is shown now.</summary>
    public virtual bool IsShown => true;

    /// <summary>Takes a key.</summary>
    /// <param name="key">The key.</param>
    /// <returns>What it does, or null if the key means nothing here.</returns>
    internal virtual DeskStep? Press(DeskKey key) => null;
}
