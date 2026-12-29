namespace Engine.Storage.Backups;

/// <summary>A backup could not be made or read. The message says why, in words for the person who asked for it.</summary>
/// <param name="code">The fixed code of the reason.</param>
/// <param name="message">What to tell people.</param>
public sealed class BackupException(string code, string message) : IOException(message)
{
    /// <summary>The fixed code of the reason, for the screens.</summary>
    public string Code { get; } = code;
}
