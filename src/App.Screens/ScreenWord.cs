namespace App.Screens;

/// <summary>The same words in both languages. A part such as {Item} becomes the word of the kind of business.</summary>
/// <param name="English">In English.</param>
/// <param name="Urdu">In Urdu.</param>
public sealed record ScreenWord(string English, string Urdu);
