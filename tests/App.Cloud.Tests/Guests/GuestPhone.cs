using System.Net.Http.Json;
using System.Text.Json;
using Engine.Runtime.Items;
using Modules.Restaurant.Menu;

namespace App.Cloud.Tests.Guests;

/// <summary>The phone of a guest. It has nothing but the code that it scanned.</summary>
internal sealed class GuestPhone(Uri cloud, string code) : IDisposable
{
    private readonly HttpClient _http = new(new SocketsHttpHandler { Expect100ContinueTimeout = TimeSpan.FromSeconds(30) }) { BaseAddress = cloud };

    public string Code { get; set; } = code;

    public string Secret { get; } = $"{Guid.NewGuid():N}{Guid.NewGuid():N}";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static object Choice(Item dish, DishSize size, decimal price, int quantity = 1, string? note = null, params Extra[] extras) => new
    {
        itemId = dish.ItemId,
        variantId = size.SizeId,
        optionIds = extras.Select(e => e.ExtraId),
        quantity,
        note,
        price,
    };

    public Task<JsonElement> CatalogAsync() => AskAsync("catalog", new { code = Code, phone = Secret });

    public Task<JsonElement> StateAsync() => AskAsync("state", new { code = Code, phone = Secret });

    public Task<JsonElement> OrderAsync(params object[] choices) => OrderAsync(Guid.NewGuid(), choices);

    public Task<JsonElement> OrderAsync(Guid attempt, params object[] choices) => AskAsync("order", new { code = Code, phone = Secret, attempt, choices });

    public Task<JsonElement> PriceAsync(params object[] choices) => AskAsync("price", new { code = Code, phone = Secret, choices });

    public Task<JsonElement> WithdrawAsync(Guid order) => AskAsync("withdraw", new { code = Code, phone = Secret, orderId = order });

    public Task<JsonElement> CallAsync(string topic) => AskAsync("call", new { code = Code, phone = Secret, topic });

    /// <summary>The answer, which has a code if it was refused.</summary>
    public async Task<JsonElement> AskAsync(string address, object question)
    {
        using var answer = await _http.PostAsJsonAsync($"/v1/guest/{address}", question, Cancel);
        return await answer.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    public async Task<string> SendTextAsync(string address, string text)
    {
        // It asks before it sends. Otherwise the answer to a text that is too large can come while the rest is still on its way, and is lost.
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/v1/guest/{address}") { Content = new StringContent(text, System.Text.Encoding.UTF8, "application/json") };
        request.Headers.ExpectContinue = true;
        using var answer = await _http.SendAsync(request, Cancel);
        return Refusal(await answer.Content.ReadFromJsonAsync<JsonElement>(Cancel));
    }

    /// <summary>The code of a refusal, or "done".</summary>
    public static string Refusal(JsonElement answer) => answer.TryGetProperty("message", out _) ? answer.GetProperty("code").GetString()! : "done";

    public void Dispose() => _http.Dispose();
}
