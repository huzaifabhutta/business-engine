namespace Engine.Storage.Sync;

/// <summary>Changed rows in the order in which they changed.</summary>
/// <param name="First">The number of the first entry. The others follow without a gap.</param>
/// <param name="PreviousFingerprint">The fingerprint of the entry before, or empty if there is none.</param>
/// <param name="StartsCopy">Whether a complete copy begins here, so that it does not matter what came before.</param>
/// <param name="IsComplete">Whether it ends between two commands. Only a very large change is sent in parts.</param>
/// <param name="Entries">The rows.</param>
public sealed record SyncBatch(long First, string PreviousFingerprint, bool StartsCopy, bool IsComplete, IReadOnlyList<SyncEntry> Entries)
{
    /// <summary>The number of the last entry.</summary>
    public long Last => First + Entries.Count - 1;
}
