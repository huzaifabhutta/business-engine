using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace App.Desk;

/// <summary>Something that a window draws again when it changes.</summary>
public abstract class Observable : INotifyPropertyChanged
{
    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Tells the window that something is different now.</summary>
    /// <param name="name">The property, or null for all of them.</param>
    protected void Changed(string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>Changes a field, and tells the window if it is really different.</summary>
    /// <typeparam name="T">What it holds.</typeparam>
    /// <param name="field">The field.</param>
    /// <param name="value">The new value.</param>
    /// <param name="name">The property.</param>
    /// <returns>Whether it was different.</returns>
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Changed(name);
        return true;
    }
}
