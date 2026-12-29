using System.Net;

namespace App.Cloud.Tests.Hard;

/// <summary>Promises a whole message, but ends somewhere in it.</summary>
internal sealed class HalfContent : HttpContent
{
    private readonly byte[] _whole;
    private readonly int _end;

    private HalfContent(HttpContent original, byte[] whole, Random random)
    {
        (_whole, _end) = (whole, random.Next(whole.Length));
        foreach (var (name, values) in original.Headers) Headers.TryAddWithoutValidation(name, values);
    }

    public static async Task<HalfContent> OfAsync(HttpContent original, Random random, CancellationToken cancel) =>
        new(original, await original.ReadAsByteArrayAsync(cancel), random);

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        await stream.WriteAsync(_whole.AsMemory(0, _end));
        await stream.FlushAsync();
        throw new IOException("Cut in the middle.");
    }

    protected override bool TryComputeLength(out long length)
    {
        length = _whole.Length;
        return true;
    }
}
