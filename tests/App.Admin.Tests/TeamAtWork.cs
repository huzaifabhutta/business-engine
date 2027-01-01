using System.Net.Http.Json;
using System.Text.Json;
using App.Cloud.Tests;
using App.Cloud.Tests.Online;
using App.Web.Json;
using Engine.Contracts.Security;
using Engine.Runtime.Online;
using Engine.Storage;

namespace App.Admin.Tests;

/// <summary>The admin program with somebody who is signed in, on the database of a running online service. It is used with nothing but HTTP.</summary>
internal sealed class TeamAtWork : IAsyncDisposable
{
    public const string Password = "correct horse battery";
    private readonly OnlineCloud _cloud;
    private readonly bool _ownsNode;

    private TeamAtWork(OnlineCloud cloud, AdminNode node, bool ownsNode) => (_cloud, Node, _ownsNode, Http) = (cloud, node, ownsNode, new HttpClient { BaseAddress = node.Address });

    public static Dictionary<string, string> Form { get; } = new()
    {
        ["businessName"] = "Karachi Darbar",
        ["siteName"] = "Gulberg",
        ["siteCode"] = "gul2",
        ["address"] = "Main Boulevard",
        ["area"] = "PRA",
        ["ownerName"] = "Nadia",
        ["phone"] = "0300 1234567",
        ["language"] = "en",
    };

    public AdminNode Node { get; }

    public HttpClient Http { get; }

    public string Name { get; private set; } = "huma";

    private SecretText Secret { get; set; } = new(string.Empty);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static AdminOptions Options(OnlineCloud cloud) => new(TestCloud.Options(cloud.Pair) with { Kinds = cloud.Kinds, Modules = [.. cloud.Kinds.Select(k => k.Module)] }, cloud.Pair.Cloud.OwnerConnection)
    {
        Address = "http://127.0.0.1:0",
        Online = new Uri("https://online.example.com"),
    };

    /// <summary>Starts the program, and lets the first admin join with the link of the server.</summary>
    public static async Task<TeamAtWork> StartAsync(OnlineCloud cloud, Func<AdminOptions, AdminOptions>? change = null)
    {
        await PostgresDatabase.PrepareAsync(cloud.Pair.Cloud.OwnerConnection, cloud.Pair.Till.Site.Modules.Structures, Cancel);
        var options = (change ?? (o => o))(Options(cloud));
        var team = new TeamAtWork(cloud, await AdminNode.StartAsync(options, Cancel), ownsNode: true);
        await team.JoinAsync(await AdminNode.InviteAsync(options, "Huma", team.Name, Cancel));
        return team;
    }

    /// <summary>Another person at another browser.</summary>
    public async Task<TeamAtWork> AddMemberAsync(string name, string role)
    {
        var link = (await DoAsync("AddMember", new { name, signInName = name.ToLowerInvariant(), role })).GetProperty("link").GetString()!;
        var other = new TeamAtWork(_cloud, Node, ownsNode: false) { Name = name.ToLowerInvariant() };
        await other.JoinAsync(link);
        return other;
    }

    public async Task JoinAsync(string link)
    {
        var code = link[(link.LastIndexOf('/') + 1)..];
        Secret = new SecretText((await DoAsync("ReadInvitation", new { code })).GetProperty("secret").GetString()!);
        await DoAsync("Join", new { code, password = Password, secondStep = NextStep() });
    }

    public Task SignInAsync() => DoAsync("SignIn", new { name = Name, password = Password, secondStep = NextStep() });

    /// <summary>The next code of the authenticator app. Time goes on, because each works once.</summary>
    public string NextStep() => StepOf(_cloud, Secret.Reveal());

    /// <summary>What the authenticator app of somebody shows next.</summary>
    public static string StepOf(OnlineCloud cloud, string secret)
    {
        cloud.Time.Now += TimeSpan.FromSeconds(30);
        return SecondStep.Show(new SecretText(secret), cloud.Time.Now);
    }

    public async Task<(Guid Business, Guid Site, string Key)> AddAsync(string? kind = null, string? name = null)
    {
        var form = new Dictionary<string, string>(Form);
        if (kind is not null) form["kind"] = kind;
        if (name is not null) form["businessName"] = name;
        return Read(await DoAsync("AddBusiness", form));
    }

    public async Task<string> CreateKeyAsync((Guid Business, Guid Site, string Key) added) => Read(await DoAsync("CreateKey", new { businessId = added.Business, siteId = added.Site })).Key;

    /// <summary>The owner opens the link that our team sent.</summary>
    public async Task<OnlineBrowser> JoinAsOwnerAsync((Guid Business, Guid Site, string Key) added, string signInName)
    {
        var link = (await DoAsync("InviteOwner", new { businessId = added.Business })).GetProperty("link").GetString()!;
        Assert.StartsWith("https://online.example.com/#/join/", link, StringComparison.Ordinal);
        var owner = _cloud.Open();
        await owner.JoinAsync(new Uri(link).PathAndQuery + new Uri(link).Fragment, signInName);
        return owner;
    }

    public async Task<JsonElement> DoAsync(string door, object? content = null)
    {
        using var answer = await PostAsync(door, content);
        var body = await answer.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.True(answer.IsSuccessStatusCode, $"{door}: {body}");
        return body;
    }

    /// <summary>The code of the refusal.</summary>
    public async Task<string> RefusalAsync(string door, object? content = null)
    {
        using var answer = await PostAsync(door, content);
        Assert.False(answer.IsSuccessStatusCode, $"{door} was not refused.");
        return (await answer.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("code").GetString()!;
    }

    public Task<HttpResponseMessage> PostAsync(string door, object? content) => Http.PostAsJsonAsync($"/v1/{door}", content ?? new { }, ApiJson.Options, Cancel);

    public static (Guid Business, Guid Site, string Key) Read(JsonElement key) =>
        (key.GetProperty("businessId").GetGuid(), key.GetProperty("siteId").GetGuid(), key.GetProperty("key").GetString()!);

    public async ValueTask DisposeAsync()
    {
        Http.Dispose();
        if (_ownsNode) await Node.DisposeAsync();
    }
}
