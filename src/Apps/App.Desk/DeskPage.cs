using App.Desk.Parts;

namespace App.Desk;

/// <summary>A screen that people go to with one key.</summary>
/// <param name="Title">What it is called.</param>
/// <param name="Key">The key.</param>
/// <param name="Create">Makes the screen.</param>
internal sealed record DeskPage(string Title, DeskKey Key, Func<DeskScreen> Create)
{
    /// <summary>Whether a screen is this page.</summary>
    public Func<DeskScreen, bool>? Owns { get; init; }

    /// <summary>Counts what waits there.</summary>
    public Func<int>? Counted { get; init; }
}
