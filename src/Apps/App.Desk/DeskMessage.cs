namespace App.Desk;

/// <summary>Short words that go away by themselves.</summary>
/// <param name="Text">The words.</param>
/// <param name="IsBad">Whether something did not work.</param>
public sealed record DeskMessage(string Text, bool IsBad);
