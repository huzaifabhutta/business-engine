using System.Net.ServerSentEvents;
using System.Text.Json;

namespace App.Site.Tests;

/// <summary>Reads the stream of changes like a screen does.</summary>
internal sealed class ChangeListener : IAsyncDisposable
{
    private readonly HttpResponseMessage _response;
    private readonly IAsyncEnumerator<SseItem<string>> _items;

    public ChangeListener(HttpResponseMessage response)
    {
        _response = response;
        _items = SseParser.Create(response.Content.ReadAsStream()).EnumerateAsync(TestContext.Current.CancellationToken)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);
    }

    /// <summary>The kind and content of the next message, or null at the end.</summary>
    public async Task<(string Kind, JsonElement Data)?> NextAsync() => await _items.MoveNextAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10))
        ? (_items.Current.EventType, JsonDocument.Parse(_items.Current.Data).RootElement)
        : null;

    /// <summary>The number and type of the next change.</summary>
    public async Task<(long Sequence, string Type)> NextChangeAsync()
    {
        var (kind, data) = (await NextAsync())!.Value;
        Assert.Equal("change", kind);
        return (data.GetProperty("sequence").GetInt64(), data.GetProperty("type").GetString()!);
    }

    public ValueTask DisposeAsync()
    {
        // Like a cable that is pulled out: nobody says goodbye.
        _response.Dispose();
        return ValueTask.CompletedTask;
    }
}
