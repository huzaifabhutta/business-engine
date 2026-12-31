using System.Net.Sockets;
using System.Text;

namespace App.Desk.Tests;

/// <summary>A network that loses things.</summary>
internal sealed class BadLine : DelegatingHandler
{
    private readonly List<string> _answers = [];
    private readonly List<(string Path, string? CommandId)> _requests = [];

    public BadLine() : this(new SocketsHttpHandler())
    {
    }

    public BadLine(HttpMessageHandler network) : base(network)
    {
    }

    /// <summary>How many answers get lost, after the site did its work.</summary>
    public int Lost { get; set; }

    /// <summary>How many answers arrive only in part.</summary>
    public int Cut { get; set; }

    /// <summary>How many answers never come.</summary>
    public int Silent { get; set; }

    /// <summary>How many requests find no connection, and .NET says so in its own way. It rarely does that instead of its usual exception.</summary>
    public int Unconnected { get; set; }

    /// <summary>Only requests to this address get into trouble, or all if it is null.</summary>
    public string? Only { get; set; }

    /// <summary>Where the requests really go, or null for the address that the app knows.</summary>
    public Uri? Target { get; set; }

    /// <summary>Runs before a request goes out, to hold it back.</summary>
    public Func<string, Task>? Before { get; set; }

    /// <summary>Runs before an answer is given, to hold it back.</summary>
    public Func<string, Task>? After { get; set; }

    /// <summary>Every request until now, with what it changes. The app may already send the next one.</summary>
    public IReadOnlyList<(string Path, string? CommandId)> Requests
    {
        get
        {
            lock (_requests) return [.. _requests];
        }
    }

    /// <summary>What the site answered, except to the request that follows its changes.</summary>
    public string[] Answers
    {
        get
        {
            lock (_requests) return [.. _answers];
        }
    }

    /// <summary>How many requests went to an address.</summary>
    public int Count(string path)
    {
        lock (_requests) return _requests.Count(r => r.Path.EndsWith(path, StringComparison.Ordinal));
    }

    /// <summary>Begins to count from here.</summary>
    public void Forget()
    {
        lock (_requests) _requests.Clear();
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        lock (_requests) _requests.Add((request.RequestUri!.AbsolutePath, request.Headers.TryGetValues("X-Command-Id", out var id) ? id.Single() : null));
        var path = request.RequestUri!.AbsolutePath;
        if (Target is not null) request.RequestUri = new Uri(Target, request.RequestUri.PathAndQuery);
        if (Before is not null) await Before(path).WaitAsync(cancellationToken);
        if (Unconnected > 0 && (Only is null || path.EndsWith(Only, StringComparison.Ordinal)))
        {
            Unconnected--;
            throw new SocketException((int)SocketError.InvalidArgument);
        }

        var response = await base.SendAsync(request, cancellationToken);
        if (!path.EndsWith("/changes", StringComparison.Ordinal))
        {
            await response.Content.LoadIntoBufferAsync(cancellationToken);
            var answer = await response.Content.ReadAsStringAsync(cancellationToken);
            lock (_requests) _answers.Add(answer);
        }

        if (After is not null) await After(path).WaitAsync(cancellationToken);
        if (Only is not null && !path.EndsWith(Only, StringComparison.Ordinal)) return response;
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
