namespace Engine.Runtime.Labels;

/// <summary>The word people see for an engine name, in one language.</summary>
/// <param name="EngineName">For example "Item".</param>
/// <param name="Language">For example "ur".</param>
/// <param name="Text">The word to show.</param>
public sealed record Label(string EngineName, string Language, string Text);
