using System.IO.Compression;
using System.Text.Json;
using Engine.Core.Refusals;
using Engine.Storage.Sync;

namespace Engine.Sync;

/// <summary>A batch on its way through the internet: JSON, compressed with gzip.</summary>
public static class SyncMessage
{
    /// <summary>The most bytes that are read after unpacking. A small message could otherwise fill the memory.</summary>
    public const int MaxUnpackedBytes = 32_000_000;

    /// <summary>Packs a batch.</summary>
    /// <param name="batch">What to send.</param>
    /// <returns>The bytes to send.</returns>
    public static byte[] Pack(SyncBatch batch)
    {
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.Optimal))
        using (var json = new Utf8JsonWriter(gzip))
        {
            json.WriteStartObject();
            json.WriteNumber("first", batch.First);
            json.WriteString("previous", batch.PreviousFingerprint);
            json.WriteBoolean("startsCopy", batch.StartsCopy);
            json.WriteBoolean("isComplete", batch.IsComplete);
            json.WriteStartArray("entries");
            foreach (var entry in batch.Entries)
            {
                json.WriteStartObject();
                json.WriteString("table", entry.Table);
                if (entry.IsRemoved) json.WriteBoolean("isRemoved", true);

                // Exactly as it was saved, because both sides calculate the fingerprint from it.
                json.WritePropertyName("row");
                json.WriteRawValue(entry.RowJson);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return packed.ToArray();
    }

    /// <summary>Unpacks a batch that someone sent. Nothing about it can be trusted.</summary>
    /// <param name="packed">The bytes.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The batch.</returns>
    /// <exception cref="RefusedException">It is too large, or no batch.</exception>
    public static async Task<SyncBatch> UnpackAsync(Stream packed, CancellationToken cancel)
    {
        try
        {
            using var json = JsonDocument.Parse(await UnzipAsync(packed, cancel).ConfigureAwait(false));
            var root = json.RootElement;
            var entries = root.GetProperty("entries").EnumerateArray().Select(e => new SyncEntry(
                e.GetProperty("table").GetString()!, e.TryGetProperty("isRemoved", out var removed) && removed.GetBoolean(), ReadRow(e.GetProperty("row")))).ToArray();
            var first = root.GetProperty("first").GetInt64();
            if (first < 1) throw Invalid(null);
            return new SyncBatch(
                first, root.GetProperty("previous").GetString()!, root.GetProperty("startsCopy").GetBoolean(), root.GetProperty("isComplete").GetBoolean(), entries);
        }
        catch (Exception problem) when (problem is JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw Invalid(problem);
        }
    }

    private static string ReadRow(JsonElement row) => row.ValueKind == JsonValueKind.Object ? row.GetRawText() : throw Invalid(null);

    private static async Task<ReadOnlyMemory<byte>> UnzipAsync(Stream packed, CancellationToken cancel)
    {
        var bytes = new MemoryStream();
        var gzip = new GZipStream(packed, CompressionMode.Decompress);
        await using (gzip.ConfigureAwait(false))
        {
            var part = new byte[81_920];
            while (await gzip.ReadAsync(part, cancel).ConfigureAwait(false) is > 0 and var count)
            {
                if (bytes.Length + count > MaxUnpackedBytes) throw new RefusedException("sync.too-large", "The message is too large.");
                bytes.Write(part, 0, count);
            }
        }

        return bytes.GetBuffer().AsMemory(0, (int)bytes.Length);
    }

    private static RefusedException Invalid(Exception? problem) =>
        new("request.invalid", problem is null ? "The message is no batch of records." : $"The message is no batch of records: {problem.Message}");
}
