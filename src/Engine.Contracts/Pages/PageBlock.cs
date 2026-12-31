namespace Engine.Contracts.Pages;

/// <summary>One part of a page that a person arranged.</summary>
/// <param name="Name">What the page calls this part.</param>
/// <param name="Width">In sixths of the page: 2, 3, 4 or 6.</param>
/// <param name="IsHidden">Whether the person does not want to see it.</param>
public sealed record PageBlock(string Name, int Width, bool IsHidden);
