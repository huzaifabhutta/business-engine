namespace App.Updates.Exchange;

/// <summary>A copy of all records, made while nobody uses them, so that a new version can try to start with the real ones.</summary>
/// <param name="data">The data folder.</param>
internal sealed class RecordsCopy(string data)
{
    /// <summary>The database, and what it has not yet written into its main file.</summary>
    private static readonly string[] Files = ["site.db", "site.db-wal", "site.db-shm"];

    private readonly string _folder = Path.Combine(data, "before-update");

    /// <summary>Copies the records.</summary>
    /// <exception cref="IOException">The disk is full, or something still uses them.</exception>
    public void Make()
    {
        using var claim = Claim();
        Remove();
        Directory.CreateDirectory(_folder);
        foreach (var file in Files.Where(f => File.Exists(Path.Combine(data, f)))) Copy(Path.Combine(data, file), Path.Combine(_folder, file));
    }

    /// <summary>Makes everything as it was. If the power fails meanwhile, doing it again has the same result.</summary>
    /// <exception cref="IOException">Something still uses the records, or the copy is gone.</exception>
    public void PutBack()
    {
        using var claim = Claim();
        if (!Directory.Exists(_folder)) throw new IOException($"The copy of the records in {_folder} is gone. Please ask for support.");
        foreach (var file in Files) File.Delete(Path.Combine(data, file));
        foreach (var file in Files.Where(f => File.Exists(Path.Combine(_folder, f)))) Copy(Path.Combine(_folder, file), Path.Combine(data, file));
    }

    /// <summary>Removes the copy.</summary>
    public void Remove()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private static void Copy(string source, string target)
    {
        using var from = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var to = new FileStream(target, FileMode.Create, FileAccess.Write);
        from.CopyTo(to);
        to.Flush(flushToDisk: true);
    }

    /// <summary>The system claims the folder in the same way, so this fails while any version of it still runs.</summary>
    private FileStream Claim() => new(Path.Combine(data, "in-use"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
}
