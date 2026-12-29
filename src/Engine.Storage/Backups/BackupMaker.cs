using System.Security.Cryptography;
using Engine.Runtime.Security;
using Microsoft.Data.Sqlite;

namespace Engine.Storage.Backups;

/// <summary>Makes backups of a site while it sells.</summary>
/// <param name="source">How to reach the database.</param>
/// <param name="workFile">A file beside the database, which only exists for a moment. It is not encrypted, like the database itself.</param>
/// <param name="folder">Where the backups go.</param>
/// <param name="key">Encrypts them.</param>
/// <param name="secrets">Gives chance.</param>
/// <param name="readFreeSpace">Tells how many bytes are free where a file is, or null if nobody knows.</param>
public sealed class BackupMaker(string source, string workFile, BackupFolder folder, RecoveryKey key, ISecretSource secrets, Func<string, long?> readFreeSpace)
{
    /// <summary>Makes a backup, proves that it can be read, and only then removes the oldest one.</summary>
    /// <param name="now">The time.</param>
    /// <param name="cancel">Stops the work. The earlier backups stay.</param>
    /// <returns>The backup.</returns>
    /// <exception cref="BackupException">It could not be made. The earlier backups stay.</exception>
    public async Task<SiteBackup> MakeAsync(DateTimeOffset now, CancellationToken cancel)
    {
        var file = folder.FileFor(now);
        var unfinished = file + BackupFolder.Unfinished;
        try
        {
            Directory.CreateDirectory(folder.Path);
            var database = new SqliteConnectionStringBuilder(source).DataSource;
            var size = new[] { database, $"{database}-wal" }.Where(File.Exists).Sum(f => new FileInfo(f).Length);
            if (readFreeSpace(workFile) < 2 * size || readFreeSpace(file) < size)
                throw new BackupException("backup.disk-full", "There is not enough free space for a backup.");

            await CopyAsync(cancel).ConfigureAwait(false);
            await WriteAsync(unfinished, cancel).ConfigureAwait(false);
            File.Move(unfinished, file, overwrite: true);
            folder.RemoveOld(file);
            return new SiteBackup(file, now);
        }
        catch (Exception problem) when (problem is UnauthorizedAccessException or IOException and not BackupException)
        {
            throw new BackupException("backup.failed", $"The backup could not be written: {problem.Message}");
        }
        finally
        {
            RemoveCopy();
            if (File.Exists(unfinished)) File.Delete(unfinished);
        }
    }

    // A log that was left by a power cut would otherwise be mixed into the next copy.
    private void RemoveCopy()
    {
        foreach (var end in new[] { string.Empty, "-journal", "-wal", "-shm" }) File.Delete(workFile + end);
    }

    /// <summary>Copies one moment of the database and checks the copy, which finds damage of the original too. Nobody who sells has to wait.</summary>
    private async Task CopyAsync(CancellationToken cancel)
    {
        RemoveCopy();
        var copy = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = workFile, Pooling = false }.ConnectionString);
        await using (copy.ConfigureAwait(false))
        {
            await copy.OpenAsync(cancel).ConfigureAwait(false);
            try
            {
                var original = new SqliteConnection(new SqliteConnectionStringBuilder(source) { Pooling = false }.ConnectionString);
                await using (original.ConfigureAwait(false))
                {
                    await original.OpenAsync(cancel).ConfigureAwait(false);
                    original.BackupDatabase(copy);
                }

                if (await DatabaseCheck.FindDamageAsync(copy, isThorough: true, cancel).ConfigureAwait(false) is { } damage) throw Damaged(damage);

                // One file, without a log beside it.
                using var command = new SqliteCommand("PRAGMA journal_mode = DELETE", copy);
                await command.ExecuteNonQueryAsync(cancel).ConfigureAwait(false);
            }
            catch (SqliteException problem) when (DatabaseCheck.IsDamage(problem))
            {
                throw Damaged(problem.Message);
            }
        }
    }

    private static BackupException Damaged(string damage) => new("backup.database-damaged", $"The database is damaged, so the earlier backups are kept: {damage}");

    private async Task WriteAsync(string file, CancellationToken cancel)
    {
        byte[] expected;
        var written = new FileStream(file, FileMode.Create, FileAccess.Write);
        await using (written.ConfigureAwait(false))
        {
            var content = File.OpenRead(workFile);
            await using (content.ConfigureAwait(false))
            {
                expected = await SHA256.HashDataAsync(content, cancel).ConfigureAwait(false);
                content.Position = 0;
                await BackupFile.WriteAsync(content, written, key, secrets, cancel).ConfigureAwait(false);
            }

            written.Flush(flushToDisk: true);
        }

        // A backup that nobody ever read is only a hope.
        using var hash = SHA256.Create();
        var backup = File.OpenRead(file);
        await using (backup.ConfigureAwait(false))
        {
            var check = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
            await using (check.ConfigureAwait(false)) await BackupFile.ReadAsync(backup, check, key, cancel).ConfigureAwait(false);
        }

        if (!hash.Hash.AsSpan().SequenceEqual(expected)) throw new BackupException("backup.failed", "The backup was not written correctly.");
    }
}
