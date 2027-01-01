namespace Engine.Sync;

/// <summary>What the computer of a branch sends to be connected.</summary>
/// <param name="Code">The code of the owner.</param>
/// <param name="Key">The key that the computer made for itself.</param>
/// <param name="Modules">The modules that this program has.</param>
/// <param name="IsInUse">Whether the computer has records already, so that only the key of a replacement is of use there.</param>
/// <param name="SiteId">The site of those records, if they can still be read.</param>
public sealed record ConnectionQuestion(string Code, string Key, IReadOnlyList<string> Modules, bool IsInUse = false, Guid? SiteId = null);
