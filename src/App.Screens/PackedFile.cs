using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace App.Screens;

/// <summary>One file of the pages, in the smallest form that a browser understands. Texts become about a quarter as long.</summary>
/// <param name="content">What is in it.</param>
/// <param name="type">Its kind, such as <c>text/css</c>.</param>
internal sealed class PackedFile(byte[] content, string type)
{
    // Close to the smallest that is possible, and many times faster than that. It is done once, when somebody first asks.
    private const int Quality = 9;
    private const int Window = 22;

    private readonly string _tag = Convert.ToHexString(SHA256.HashData(content))[..32];
    private readonly Lazy<byte[]> _brotli = new(() => PackWithBrotli(content));
    private readonly Lazy<byte[]> _gzip = new(() => PackWithGzip(content));

    // Pictures and fonts are packed already.
    private readonly bool _isText = type.StartsWith("text/", StringComparison.Ordinal) || type is "image/svg+xml" or "application/json";

    /// <summary>The answer for one browser. If it has the file already, only that is said.</summary>
    /// <param name="http">Its question.</param>
    /// <returns>The file.</returns>
    public IResult AnswerTo(HttpContext http)
    {
        if (!_isText) return Results.Bytes(content, type, entityTag: new EntityTagHeaderValue($"\"{_tag}\""));
        http.Response.Headers.Vary = HeaderNames.AcceptEncoding;
        var (body, encoding) = Accepts(http, "br") ? (_brotli.Value, "br") : Accepts(http, "gzip") ? (_gzip.Value, "gzip") : (content, null);
        if (encoding is not null) http.Response.Headers.ContentEncoding = encoding;
        return Results.Bytes(body, type.StartsWith("text/", StringComparison.Ordinal) ? $"{type}; charset=utf-8" : type,
            entityTag: new EntityTagHeaderValue($"\"{_tag}{(encoding is null ? string.Empty : $"-{encoding}")}\""));
    }

    // Browsers only offer Brotli over an encrypted connection, or on the computer itself.
    private static bool Accepts(HttpContext http, string encoding) =>
        http.Request.GetTypedHeaders().AcceptEncoding.Any(e => e.Value.Equals(encoding, StringComparison.OrdinalIgnoreCase) && e.Quality is null or > 0);

    private static byte[] PackWithBrotli(byte[] content)
    {
        var packed = new byte[BrotliEncoder.GetMaxCompressedLength(content.Length)];
        return BrotliEncoder.TryCompress(content, packed, out var length, Quality, Window) ? packed[..length] : throw new InvalidOperationException("The file could not be packed.");
    }

    private static byte[] PackWithGzip(byte[] content)
    {
        using var packed = new MemoryStream();
        using (var packer = new GZipStream(packed, CompressionLevel.Optimal, leaveOpen: true)) packer.Write(content);
        return packed.ToArray();
    }
}
