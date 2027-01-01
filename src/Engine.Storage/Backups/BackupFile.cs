using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using Engine.Runtime.Security;

namespace Engine.Storage.Backups;

/// <summary>
/// An encrypted file. After a mark and the salt come parts of 1 MB, each compressed and encrypted by itself. Every part knows its place and
/// whether it is the last one, so that nothing can be changed, moved or left out without being noticed.
/// </summary>
public static class BackupFile
{
    internal const int TagLength = 16;
    private const int SaltLength = 16;
    private const int PartLength = 1 << 20;

    // Compressing what cannot be compressed adds a little.
    private const int LongestPart = PartLength + (PartLength / 16);
    private const int HeadLength = 1 + sizeof(int);

    private static ReadOnlySpan<byte> Mark => "ENGINE1\n"u8;

    /// <summary>Encrypts everything.</summary>
    /// <param name="content">What to protect.</param>
    /// <param name="file">Where it goes.</param>
    /// <param name="key">The key.</param>
    /// <param name="secrets">Gives chance.</param>
    /// <param name="cancel">Stops between two parts.</param>
    /// <returns>A task that ends when all of it was written.</returns>
    public static async Task WriteAsync(Stream content, Stream file, RecoveryKey key, ISecretSource secrets, CancellationToken cancel)
    {
        var salt = secrets.Create(SaltLength);
        await file.WriteAsync((byte[])[.. Mark, .. salt], cancel).ConfigureAwait(false);
        using var cipher = key.CreateCipher(salt);
        var plain = new byte[PartLength];
        for (var number = 0L; ; number++)
        {
            var count = await content.ReadAtLeastAsync(plain, PartLength, throwOnEndOfStream: false, cancel).ConfigureAwait(false);

            // The last part is always empty, also when nothing at all was protected.
            var part = Compress(plain.AsSpan(0, count));
            var head = new byte[HeadLength];
            head[0] = count == 0 ? (byte)1 : (byte)0;
            BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(1), part.Length);
            var tag = new byte[TagLength];
            cipher.Encrypt(Nonce(number), part, part, tag, head);
            await file.WriteAsync(head, cancel).ConfigureAwait(false);
            await file.WriteAsync(part, cancel).ConfigureAwait(false);
            await file.WriteAsync(tag, cancel).ConfigureAwait(false);
            if (count == 0) return;
        }
    }

    /// <summary>Reads the beginning, and refuses a file of something else before anybody is asked for a key.</summary>
    /// <param name="file">The file, from its beginning. Afterwards it stands behind the mark of a backup.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <exception cref="BackupException">It is no backup of this program.</exception>
    public static async Task CheckMarkAsync(Stream file, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(file);
        var start = new byte[Mark.Length];
        var count = await file.ReadAtLeastAsync(start, start.Length, throwOnEndOfStream: false, cancel).ConfigureAwait(false);
        if (!Mark[..count].SequenceEqual(start.AsSpan(0, count))) throw new BackupException("backup.no-backup", "This file is not a backup of this program.");
        if (count < start.Length) throw Incomplete();
    }

    /// <summary>Decrypts everything, and checks that it is complete and unchanged.</summary>
    /// <param name="file">The encrypted file.</param>
    /// <param name="content">Where the content goes. After an exception it is incomplete and must not be used.</param>
    /// <param name="key">The key.</param>
    /// <param name="cancel">Stops between two parts.</param>
    /// <returns>A task that ends when all of it was checked and written.</returns>
    /// <exception cref="BackupException">The key is another one, or the file is no complete backup.</exception>
    public static async Task ReadAsync(Stream file, Stream content, RecoveryKey key, CancellationToken cancel)
    {
        await CheckMarkAsync(file, cancel).ConfigureAwait(false);
        using var cipher = key.CreateCipher(await TakeAsync(file, SaltLength, cancel).ConfigureAwait(false));
        for (var number = 0L; ; number++)
        {
            var head = await TakeAsync(file, HeadLength, cancel).ConfigureAwait(false);
            var length = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(1));
            if (length is < 0 or > LongestPart) throw Changed();
            var part = await TakeAsync(file, length, cancel).ConfigureAwait(false);
            var tag = await TakeAsync(file, TagLength, cancel).ConfigureAwait(false);
            try
            {
                cipher.Decrypt(Nonce(number), part, tag, part, head);
            }
            catch (AuthenticationTagMismatchException) when (number == 0)
            {
                throw new BackupException("backup.wrong-key", "The recovery key does not fit this backup, or the file was changed.");
            }
            catch (AuthenticationTagMismatchException)
            {
                throw Changed();
            }

            if (head[0] == 1) break;
            await DecompressAsync(part, content, cancel).ConfigureAwait(false);
        }

        if (file.ReadByte() >= 0) throw Changed();
    }

    private static BackupException Incomplete() => new("backup.incomplete", "This backup is not complete. Use another one.");

    private static BackupException Changed() => new("backup.changed", "This backup is damaged. Use another one.");

    private static byte[] Nonce(long number)
    {
        // Counting is safe, because each file has a key of its own.
        var nonce = new byte[12];
        BinaryPrimitives.WriteInt64LittleEndian(nonce, number);
        return nonce;
    }

    private static byte[] Compress(ReadOnlySpan<byte> plain)
    {
        using var packed = new MemoryStream();
        using (var zip = new DeflateStream(packed, CompressionLevel.Fastest)) zip.Write(plain);
        return packed.ToArray();
    }

    private static async Task DecompressAsync(byte[] part, Stream content, CancellationToken cancel)
    {
        var zip = new DeflateStream(new MemoryStream(part), CompressionMode.Decompress);
        await using (zip.ConfigureAwait(false)) await zip.CopyToAsync(content, cancel).ConfigureAwait(false);
    }

    private static async Task<byte[]> TakeAsync(Stream file, int count, CancellationToken cancel)
    {
        var bytes = new byte[count];
        return await file.ReadAtLeastAsync(bytes, count, throwOnEndOfStream: false, cancel).ConfigureAwait(false) == count
            ? bytes : throw Incomplete();
    }
}
