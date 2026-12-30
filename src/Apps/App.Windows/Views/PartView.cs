using System.ComponentModel;
using System.Windows.Controls;
using App.Desk.Parts;

namespace App.Windows.Views;

/// <summary>Draws one part of a screen.</summary>
internal abstract class PartView : Decorator, IDisposable
{
    private readonly Part _part;

    protected PartView(Part part)
    {
        _part = part;
        part.PropertyChanged += Draw;
    }

    /// <summary>Whether it takes all the room that is left, and is scrolled by itself.</summary>
    public virtual bool IsLarge => false;

    /// <summary>Whether keys work on it now.</summary>
    protected bool IsUsed => _part.IsActive;

    /// <summary>Takes the keyboard, if letters go into it directly.</summary>
    /// <returns>Whether it did.</returns>
    public virtual bool TakeKeyboard() => false;

    public void Dispose() => _part.PropertyChanged -= Draw;

    /// <summary>Shows how the part is now.</summary>
    protected abstract void Draw();

    private void Draw(object? sender, PropertyChangedEventArgs change) => Draw();
}
