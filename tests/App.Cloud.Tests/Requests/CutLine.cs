using App.Cloud.Tests.Hard;

namespace App.Cloud.Tests.Requests;

/// <summary>Cuts the connection before a question, in the middle of it, while the cloud holds it, or just before the answer arrives.</summary>
internal sealed class CutLine(Random random) : DelegatingHandler(new SocketsHttpHandler())
{
    private const int Kinds = 4;

    public bool IsSharp { get; set; } = true;

    /// <summary>How often it was cut in each of these ways.</summary>
    public int[] Cuts { get; } = new int[Kinds];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        int moment, milliseconds;
        lock (random) (moment, milliseconds) = (IsSharp ? random.Next(Kinds + 1) : Kinds, random.Next(10));
        if (moment == 0) throw Cut(moment);
        if (moment == 1) request.Content = await HalfContent.OfAsync(request.Content!, new Random(milliseconds), cancellationToken);
        using var cut = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (moment == 2) cut.CancelAfter(milliseconds);
        try
        {
            var response = await base.SendAsync(request, cut.Token);
            if (moment != 3) return response;
            response.Dispose();
            throw Cut(moment);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw Cut(moment);
        }
        catch (HttpRequestException) when (moment == 1)
        {
            throw Cut(moment);
        }
    }

    private HttpRequestException Cut(int moment)
    {
        Interlocked.Increment(ref Cuts[moment]);
        return new HttpRequestException("The connection was cut.");
    }
}
