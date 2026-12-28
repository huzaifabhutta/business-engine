using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using App.Web.Identity;
using Engine.Contracts.Commands;
using Engine.Contracts.Queries;
using Engine.Contracts.Security;
using Engine.Runtime.Json;

namespace App.Site.Tests;

/// <summary>A counter, tablet or other screen that knows the site only through the network.</summary>
internal sealed class Screen(Uri address, Guid business, Guid site) : IDisposable
{
    public static readonly JsonSerializerOptions Json = CreateOptions();

    public HttpClient Http { get; } = new() { BaseAddress = address, Timeout = TimeSpan.FromSeconds(20) };

    public Guid Device { get; init; } = Guid.NewGuid();

    public SecretText Key { get; init; } = new($"{Guid.NewGuid():N}{Guid.NewGuid():N}");

    public Guid User { get; set; }

    public string? Code { get; set; }

    public async Task SignInAsync(Guid user, SecretText pin)
    {
        User = user;
        var result = await SendAsync(new SignIn(pin));
        Assert.Equal(SignInStatus.SignedIn, result.Status);
        Code = result.Code!.Reveal();
    }

    public Task<TResult> SendAsync<TResult>(ICommand<TResult> command, Guid? commandId = null) => ReadAsync<TResult>(PostAsync(command, commandId));

    public Task<TResult> AskAsync<TResult>(IQuery<TResult> query) => ReadAsync<TResult>(PostAsync(query));

    /// <summary>The status and code of a refusal.</summary>
    public async Task<(HttpStatusCode Status, string Code)> RefusalAsync(object operation)
    {
        using var response = await PostAsync(operation);
        return await RefusalAsync(response);
    }

    public static async Task<(HttpStatusCode Status, string Code)> RefusalAsync(HttpResponseMessage response) =>
        (response.StatusCode, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!);

    public Task<HttpResponseMessage> PostAsync(object operation, Guid? commandId = null)
    {
        var type = operation.GetType();
        var isCommand = type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICommand<>));
        var module = type.Namespace!.Split('.') is ["Modules", var name, ..] ? $"{name.ToLowerInvariant()}." : string.Empty;
        return SendAsync(
            HttpMethod.Post, $"/v1/{(isCommand ? "commands" : "queries")}/{module}{type.Name}", JsonContent.Create(operation, type, options: Json), commandId);
    }

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, HttpContent? content = null, Guid? commandId = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };
        AddHeaders(request.Headers, commandId ?? Guid.NewGuid());
        return Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
    }

    /// <summary>Listens to changes until it is disposed.</summary>
    public async Task<ChangeListener> ListenAsync(long? after = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"/v1/changes?after={after}");
        AddHeaders(request.Headers, Guid.NewGuid());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return new ChangeListener(response);
    }

    public void Dispose() => Http.Dispose();

    private static async Task<TResult> ReadAsync<TResult>(Task<HttpResponseMessage> request)
    {
        using var response = await request;
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.IsSuccessStatusCode, text);
        using var document = JsonDocument.Parse(text);
        return document.RootElement.GetProperty("result").Deserialize<TResult>(Json)!;
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(EngineJson.Options);
        options.Converters.Insert(0, new RevealingConverter());
        return options;
    }

    private void AddHeaders(HttpRequestHeaders headers, Guid commandId)
    {
        headers.Add(RequestHeaders.BusinessId, $"{business}");
        headers.Add(RequestHeaders.SiteId, $"{site}");
        headers.Add(RequestHeaders.DeviceId, $"{Device}");
        headers.Add(RequestHeaders.DeviceKey, Key.Reveal());
        headers.Add(RequestHeaders.CommandId, $"{commandId}");
        if (User != Guid.Empty) headers.Add(RequestHeaders.UserId, $"{User}");
        if (Code is not null) headers.Add(RequestHeaders.SignInCode, Code);
    }
}
