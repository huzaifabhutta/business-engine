namespace Engine.Sync;

/// <summary>What the computer of a branch sends to be connected.</summary>
/// <param name="Code">The code of the owner.</param>
/// <param name="Key">The key that the computer made for itself.</param>
/// <param name="Modules">The modules that this program has.</param>
public sealed record ConnectionQuestion(string Code, string Key, IReadOnlyList<string> Modules);
