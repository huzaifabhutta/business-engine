using System.IO.Compression;
using System.Text.Json;
using Engine.Core.Refusals;
using Engine.Runtime.Json;
using Engine.Runtime.Requests;
using Engine.Runtime.Settings;
using Engine.Storage.Sync;

namespace Engine.Sync;

/// <summary>What travels through the internet: JSON, compressed with gzip.</summary>
public static class SyncMessage
{
    /// <summary>The most bytes that are read after unpacking. A small message could otherwise fill the memory.</summary>
    public const int MaxUnpackedBytes = 32_000_000;

    /// <summary>The same for what comes from the cloud. A site needs all settings at once, and even 100,000 items are far less.</summary>
    private const int MaxUnpackedAnswer = 128_000_000;

    // Nothing may be missing or empty that the records promise.
    private static readonly JsonSerializerOptions Strict = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <summary>Packs a batch.</summary>
    /// <param name="batch">What to send.</param>
    /// <returns>The bytes to send.</returns>
    public static byte[] Pack(SyncBatch batch) => Zip(json =>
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
    });

    /// <summary>Packs the figures of a site.</summary>
    /// <param name="comparison">What to send.</param>
    /// <returns>The bytes to send.</returns>
    public static byte[] Pack(SyncComparison comparison) => Zip(json => JsonSerializer.Serialize(json, comparison, Strict));

    /// <summary>Packs settings for a site.</summary>
    /// <param name="download">What to send.</param>
    /// <returns>The bytes to send.</returns>
    public static byte[] Pack(SettingsDownload download) => Zip(json => JsonSerializer.Serialize(json, download, Strict));

    /// <summary>Packs a part of a table.</summary>
    /// <param name="rows">What to send.</param>
    /// <returns>The bytes to send.</returns>
    public static byte[] Pack(SyncRows rows) => Zip(json => JsonSerializer.Serialize(json, rows, Strict));

    /// <summary>Packs the question of a site about orders from the internet.</summary>
    /// <param name="question">What to send.</param>
    /// <returns>The bytes to send.</returns>
    public static byte[] Pack(RequestQuestion question) => Zip(json => JsonSerializer.Serialize(json, question, EngineJson.Options));

    /// <summary>Packs the orders from the internet that concern a site.</summary>
    /// <param name="list">What to send.</param>
    /// <returns>The bytes to send.</returns>
    public static byte[] Pack(RequestList list) => Zip(json => JsonSerializer.Serialize(json, list, EngineJson.Options));

    /// <summary>Unpacks the question of a site. Nothing about it can be trusted.</summary>
    /// <param name="packed">The bytes.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The question.</returns>
    /// <exception cref="RefusedException">It is too large, or no question.</exception>
    public static Task<RequestQuestion> UnpackQuestionAsync(Stream packed, CancellationToken cancel) => ReadAsync(packed, ReadAsEngine<RequestQuestion>, cancel);

    /// <summary>Unpacks the orders that came from the cloud.</summary>
    /// <param name="packed">The bytes.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The list. Half of it is never returned.</returns>
    /// <exception cref="RefusedException">It is too large, or not all of it came.</exception>
    public static Task<RequestList> UnpackRequestsAsync(Stream packed, CancellationToken cancel) => ReadAsync(packed, ReadAsEngine<RequestList>, cancel);

    /// <summary>Unpacks a part of a table that came from the cloud.</summary>
    /// <param name="packed">The bytes.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The rows. Half of them are never returned.</returns>
    /// <exception cref="RefusedException">They are too large, or not all of them came.</exception>
    public static Task<SyncRows> UnpackRowsAsync(Stream packed, CancellationToken cancel) => ReadAsync(packed, Read<SyncRows>, cancel, MaxUnpackedAnswer);

    /// <summary>Unpacks settings that came from the cloud.</summary>
    /// <param name="packed">The bytes.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The settings. Half of them are never returned.</returns>
    /// <exception cref="RefusedException">They are too large, or not all of them came.</exception>
    public static Task<SettingsDownload> UnpackSettingsAsync(Stream packed, CancellationToken cancel) =>
        ReadAsync(packed, Read<SettingsDownload>, cancel, MaxUnpackedAnswer);

    /// <summary>Unpacks a batch that someone sent. Nothing about it can be trusted.</summary>
    /// <param name="packed">The bytes.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The batch.</returns>
    /// <exception cref="RefusedException">It is too large, or no batch.</exception>
    public static Task<SyncBatch> UnpackAsync(Stream packed, CancellationToken cancel) => ReadAsync(
        packed,
        bytes =>
        {
            using var json = JsonDocument.Parse(bytes);
            var root = json.RootElement;
            var entries = root.GetProperty("entries").EnumerateArray().Select(e => new SyncEntry(
                e.GetProperty("table").GetString()!, e.TryGetProperty("isRemoved", out var removed) && removed.GetBoolean(), ReadRow(e.GetProperty("row")))).ToArray();
            var first = root.GetProperty("first").GetInt64();
            return first < 1 ? throw new FormatException("The first number is wrong.") : new SyncBatch(
                first, root.GetProperty("previous").GetString()!, root.GetProperty("startsCopy").GetBoolean(), root.GetProperty("isComplete").GetBoolean(), entries);
        },
        cancel);

    /// <summary>Unpacks figures that someone sent. Nothing about them can be trusted.</summary>
    /// <param name="packed">The bytes.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The figures.</returns>
    /// <exception cref="RefusedException">They are too large, or no figures.</exception>
    public static Task<SyncComparison> UnpackComparisonAsync(Stream packed, CancellationToken cancel) => ReadAsync(packed, Read<SyncComparison>, cancel);

    private static T Read<T>(ReadOnlyMemory<byte> bytes) =>
        JsonSerializer.Deserialize<T>(bytes.Span, Strict) ?? throw new FormatException("There is nothing in it.");

    // Orders have exact amounts, which the engine writes in its own way.
    private static T ReadAsEngine<T>(ReadOnlyMemory<byte> bytes) =>
        JsonSerializer.Deserialize<T>(bytes.Span, EngineJson.Options) ?? throw new FormatException("There is nothing in it.");

    private static string ReadRow(JsonElement row) =>
        row.ValueKind == JsonValueKind.Object ? row.GetRawText() : throw new FormatException("A row is no object.");

    private static byte[] Zip(Action<Utf8JsonWriter> write)
    {
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.Optimal))
        using (var json = new Utf8JsonWriter(gzip)) write(json);
        return packed.ToArray();
    }

    private static async Task<T> ReadAsync<T>(Stream packed, Func<ReadOnlyMemory<byte>, T> read, CancellationToken cancel, int most = MaxUnpackedBytes)
    {
        try
        {
            return read(await UnzipAsync(packed, most, cancel).ConfigureAwait(false));
        }
        catch (Exception problem) when (problem is JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new RefusedException("request.invalid", $"The message cannot be understood: {problem.Message}");
        }
    }

    private static async Task<ReadOnlyMemory<byte>> UnzipAsync(Stream packed, int most, CancellationToken cancel)
    {
        var bytes = new MemoryStream();
        var gzip = new GZipStream(packed, CompressionMode.Decompress);
        await using (gzip.ConfigureAwait(false))
        {
            var part = new byte[81_920];
            while (await gzip.ReadAsync(part, cancel).ConfigureAwait(false) is > 0 and var count)
            {
                if (bytes.Length + count > most) throw new RefusedException("sync.too-large", "The message is too large.");
                bytes.Write(part, 0, count);
            }
        }

        return bytes.GetBuffer().AsMemory(0, (int)bytes.Length);
    }
}
