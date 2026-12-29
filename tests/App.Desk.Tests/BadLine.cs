using System.Text;

namespace App.Desk.Tests;

/// <summary>A network that loses things.</summary>
internal sealed class BadLine : DelegatingHandler
{
    public BadLine() : base(new SocketsHttpHandler())
    {
    }

    /// <summary>How many answers get lost, after the site did its work.</summary>
    public int Lost { get; set; }

    /// <summary>How many answers arrive only in part.</summary>
    public int Cut { get; set; }

    /// <summary>How many answers never come.</summary>
    public int Silent { get; set; }

    /// <summary>Every request with what it changes.</summary>
    public List<(string Path, string? CommandId)> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        lock (Requests) Requests.Add((request.RequestUri!.AbsolutePath, request.Headers.TryGetValues("X-Command-Id", out var id) ? id.Single() : null));
        var response = await base.SendAsync(request, cancellationToken);
        if (Lost > 0)
        {
            Lost--;
            throw new HttpRequestException("The network was gone.");
        }

        if (Silent > 0)
        {
            Silent--;
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        if (Cut > 0)
        {
            Cut--;
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            response.Content = new StringContent(text[..(text.Length / 2)], Encoding.UTF8, "application/json");
        }

        return response;
    }
}
