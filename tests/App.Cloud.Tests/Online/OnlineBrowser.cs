using System.Net.Http.Json;
using System.Text.Json;
using App.Web.Identity;
using App.Web.Json;
using Engine.Contracts.Security;
using Engine.Runtime.Online;

namespace App.Cloud.Tests.Online;

/// <summary>Talks to the cloud as the pages do, with nothing but HTTP.</summary>
internal sealed class OnlineBrowser(OnlineCloud cloud) : IDisposable
{
    public const string Password = "correct horse battery";

    public HttpClient Http { get; } = new() { BaseAddress = cloud.Node.Address };

    public Guid Business { get; set; }

    public Guid Site { get; set; }

    public Guid User { get; private set; }

    public string? Code { get; private set; }

    public SecretText Secret { get; private set; } = new("");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>The next code of the authenticator app. Time goes on, because each works once.</summary>
    public string NextStep()
    {
        cloud.Time.Now += TimeSpan.FromSeconds(30);
        return SecondStep.Show(Secret, cloud.Time.Now);
    }

    public async Task<JsonElement> JoinAsync(string link, string name)
    {
        var parts = link.Split('/');
        var (business, site, user, code) = (parts[3], parts[4], parts[5], parts[6]);
        var info = await SendAsync("queries/ReadInvitation", new { businessId = business, siteId = site, userId = user, code });
        Secret = new SecretText(info.GetProperty("secret").GetString()!);
        Keep(await SendAsync("commands/Join", new { businessId = business, siteId = site, userId = user, code, signInName = name, password = Password, secondStep = NextStep() }));
        return info;
    }

    public async Task<bool> SignInAsync(string name, string password = Password, string? step = null)
    {
        var answer = await SendAsync("commands/SignInWithPassword", new { signInName = name, password, secondStep = step ?? NextStep() });
        if (answer.GetProperty("isSignedIn").GetBoolean()) Keep(answer);
        return answer.GetProperty("isSignedIn").GetBoolean();
    }

    /// <summary>Opens a business as support.</summary>
    public async Task VisitAsync(object visit) => Keep(await SendAsync("commands/VisitAsSupport", visit));

    public Task<JsonElement> AskAsync(string query, object? content = null) => SendAsync($"queries/{query}", content ?? new { });

    public Task<JsonElement> DoAsync(string command, object content) => SendAsync($"commands/{command}", content);

    /// <summary>The code of the refusal.</summary>
    public async Task<string> RefusalAsync(string path, object content)
    {
        using var answer = await PostAsync($"/v1/{path}", content);
        Assert.False(answer.IsSuccessStatusCode, $"{path} was not refused.");
        return (await answer.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("code").GetString()!;
    }

    public Task<HttpResponseMessage> PostAsync(string address, object? content, string method = "POST")
    {
        var request = new HttpRequestMessage(new HttpMethod(method), address);
        if (content is not null) request.Content = JsonContent.Create(content, options: ApiJson.Options);
        foreach (var (name, value) in new[]
        {
            (RequestHeaders.BusinessId, $"{Business}"), (RequestHeaders.SiteId, $"{Site}"), (RequestHeaders.SignInCode, Code), (RequestHeaders.CommandId, $"{Guid.NewGuid()}"),
        })
        {
            if (value is not null) request.Headers.Add(name, value);
        }

        return Http.SendAsync(request, Cancel);
    }

    public void Dispose() => Http.Dispose();

    private async Task<JsonElement> SendAsync(string path, object content)
    {
        using var answer = await PostAsync($"/v1/{path}", content);
        var body = await answer.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.True(answer.IsSuccessStatusCode, $"{path}: {body}");
        return body.GetProperty("result");
    }

    private void Keep(JsonElement answer)
    {
        Code = answer.GetProperty("code").GetString();
        (Business, Site, User) = (answer.GetProperty("businessId").GetGuid(), answer.GetProperty("siteId").GetGuid(), answer.GetProperty("userId").GetGuid());
    }
}
