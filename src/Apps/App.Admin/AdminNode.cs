using System.Text.Json;
using App.Admin.Businesses;
using App.Admin.Doors;
using App.Admin.Team;
using App.Admin.Updates;
using App.Cloud;
using App.Cloud.Online;
using App.Screens;
using App.Web;
using App.Web.Json;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Security;
using Engine.Storage;
using Engine.Storage.Sync;
using Engine.Storage.Team;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace App.Admin;

/// <summary>The program for our own team.</summary>
internal sealed partial class AdminNode : IAsyncDisposable
{
    /// <summary>Where the browser keeps who is signed in. No script can read it, and no other page can send it.</summary>
    internal const string Cookie = "admin";

    /// <summary>A person needs a few. The lock of each name comes much earlier.</summary>
    internal const int MostSignInsInHour = 60;

    private const string Folder = "/v1/";
    private const int LargestQuestion = 100_000;
    private readonly WebApplication _web;
    private readonly PostgresDatabase _ours;
    private readonly PostgresDatabase _theirs;
    private readonly TeamDesk _team;
    private readonly HourlyLimit _hourly = new();
    private readonly ILogger _log;

    private AdminNode(WebApplication web, AdminOptions options)
    {
        var (cloud, ids) = (options.Cloud, new SystemIdSource(options.Cloud.Time));
        _web = web;
        _log = web.Services.GetRequiredService<ILogger<AdminNode>>();
        _ours = new PostgresDatabase(options.OwnerDatabase, CloudNode.NodeId, cloud.Time, ids);
        _theirs = new PostgresDatabase(cloud.Database, CloudNode.NodeId, cloud.Time, ids);
        var store = new TeamStore(_ours);
        _team = CreateTeam(options, store);
        var businesses = new BusinessDesk(_ours, _theirs, OnlineApi.CreateEngine(cloud, _theirs, _log), store, _team, new CloudRecoveryKeys(_ours, OnlineApi.CreateBox(cloud), cloud.Time), cloud.Kinds, options.Online, ids, cloud.Time);
        Doors = CreateDoors(businesses, new UpdateDesk(cloud.Releases, store, _team), new ActionList(store, businesses));
    }

    /// <summary>All that the pages can ask for.</summary>
    internal IReadOnlyList<Door> Doors { get; }

    /// <summary>Where it listens.</summary>
    public Uri Address => new(_web.Urls.First());

    /// <summary>Starts to listen.</summary>
    /// <param name="options">How to start.</param>
    /// <param name="cancel">Stops the start.</param>
    /// <returns>The node. Dispose it to stop.</returns>
    public static async Task<AdminNode> StartAsync(AdminOptions options, CancellationToken cancel = default)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
        builder.WebHost.UseUrls(options.Address);
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = LargestQuestion;
        });
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
        var web = builder.Build();

        // The server in front of this program says who really asks, and whether it was encrypted. Only one on this computer is believed.
        web.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto });
        var node = new AdminNode(web, options);
        ScreenPages.MapProgram(web, typeof(AdminNode).Assembly);
        foreach (var door in node.Doors) web.MapPost($"{Folder}{door.Name}", http => node.AnswerAsync(http, door));
        await web.StartAsync(cancel).ConfigureAwait(false);
        return node;
    }

    /// <summary>Makes a link for an admin, for whoever runs the server.</summary>
    /// <param name="options">How to reach the database.</param>
    /// <param name="name">What they are called.</param>
    /// <param name="signInName">What they type to sign in.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>What comes after the address of this program.</returns>
    public static async Task<string> InviteAsync(AdminOptions options, string name, string signInName, CancellationToken cancel = default)
    {
        var database = new PostgresDatabase(options.OwnerDatabase, CloudNode.NodeId, options.Cloud.Time, new SystemIdSource(options.Cloud.Time));
        await using (database.ConfigureAwait(false))
            return LinkOf(await CreateTeam(options, new TeamStore(database)).InviteFromServerAsync(name, signInName, cancel).ConfigureAwait(false));
    }

    /// <summary>Waits until someone stops the program.</summary>
    /// <returns>A task that ends then.</returns>
    public Task WaitForStopAsync() => _web.WaitForShutdownAsync();

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _web.StopAsync().ConfigureAwait(false);
        await _web.DisposeAsync().ConfigureAwait(false);
        _hourly.Dispose();
        await _ours.DisposeAsync().ConfigureAwait(false);
        await _theirs.DisposeAsync().ConfigureAwait(false);
    }

    private static TeamDesk CreateTeam(AdminOptions options, TeamStore store)
    {
        var secrets = new SystemSecretSource();
        return new TeamDesk(store, new PinHasher(secrets, options.Cloud.PasswordRounds), OnlineApi.CreateBox(options.Cloud), secrets, new SystemIdSource(options.Cloud.Time), options.Cloud.Time);
    }

    /// <summary>The secret is behind the #, which browsers never send anywhere.</summary>
    private static string LinkOf(string code) => $"/#/join/{code}";

    private IReadOnlyList<Door> CreateDoors(BusinessDesk businesses, UpdateDesk updates, ActionList actions) =>
    [
        Open<EnterTeam>("SignIn", async (q, cancel) => new Entry(await _team.SignInAsync(q, cancel).ConfigureAwait(false))),
        Open<ReadTeamInvitation>("ReadInvitation", async (q, cancel) => await _team.ReadInvitationAsync(q, cancel).ConfigureAwait(false)),
        Open<JoinTeam>("Join", async (q, cancel) => new Entry(await _team.JoinAsync(q, cancel).ConfigureAwait(false))),

        For<Nothing>(TeamRole.Support, "ReadMe", (_, by, _) => Task.FromResult<object?>(new PersonAnswer(by.Name, by.Role))),
        For<Nothing>(TeamRole.Support, "ListBusinesses", async (_, by, cancel) => await businesses.ListAsync(by.Role == TeamRole.Admin, cancel).ConfigureAwait(false)),
        For<OneBusiness>(TeamRole.Support, "ReadBusiness", async (q, by, cancel) => await businesses.ReadAsync(q.BusinessId, by.Role == TeamRole.Admin, cancel).ConfigureAwait(false)),
        For<OneSite>(TeamRole.Support, "ReplaceComputer", async (q, by, cancel) => await businesses.GiveKeyAsync(new NewKey(q.BusinessId, q.SiteId, true), by, cancel).ConfigureAwait(false)),

        For<NewBusiness>(TeamRole.Admin, "AddBusiness", async (q, by, cancel) => await businesses.AddAsync(q, by, cancel).ConfigureAwait(false)),
        For<NewBranch>(TeamRole.Admin, "AddBranch", async (q, by, cancel) => await businesses.AddBranchAsync(q, by, cancel).ConfigureAwait(false)),
        For<OneSite>(TeamRole.Admin, "CreateKey", async (q, by, cancel) => await businesses.GiveKeyAsync(new NewKey(q.BusinessId, q.SiteId, false), by, cancel).ConfigureAwait(false)),
        For<ChangeContact>(TeamRole.Admin, "ChangeContact", (q, by, cancel) => Done(businesses.ChangeContactAsync(q, by, cancel))),
        For<NewPayment>(TeamRole.Admin, "RecordPayment", (q, by, cancel) => Done(businesses.RecordPaymentAsync(q, by, cancel))),
        For<LicenceStop>(TeamRole.Admin, "StopLicence", (q, by, cancel) => Done(businesses.StopLicenceAsync(q, by, cancel))),
        For<OneSite>(TeamRole.Admin, "ShowRecoveryKeys", async (q, by, cancel) => await businesses.ShowRecoveryKeysAsync(q, by, cancel).ConfigureAwait(false)),
        For<OneBusiness>(TeamRole.Admin, "InviteOwner", async (q, by, cancel) => await businesses.InviteOwnerAsync(q.BusinessId, by, cancel).ConfigureAwait(false)),

        For<Nothing>(TeamRole.Admin, "ListUpdates", (_, _, _) => Task.FromResult<object?>(updates.List())),
        For<NewOffer>(TeamRole.Admin, "OfferUpdate", (q, by, cancel) => Done(updates.OfferAsync(q, by, cancel))),
        For<OneRelease>(TeamRole.Admin, "WithdrawUpdate", (q, by, cancel) => Done(updates.WithdrawAsync(q, by, cancel))),

        For<Nothing>(TeamRole.Admin, "ListTeam", async (_, _, cancel) => await _team.ListAsync(cancel).ConfigureAwait(false)),
        For<Nothing>(TeamRole.Admin, "ListActions", async (_, _, cancel) => await actions.ReadAsync(cancel).ConfigureAwait(false)),
        For<NewMember>(TeamRole.Admin, "AddMember", async (q, by, cancel) => new { Link = LinkOf(await _team.AddAsync(q, by, cancel).ConfigureAwait(false)) }),
        For<OneMember>(TeamRole.Admin, "InviteMember", async (q, by, cancel) => new { Link = LinkOf(await _team.InviteAgainAsync(q.MemberId, by, cancel).ConfigureAwait(false)) }),
        For<OneMember>(TeamRole.Admin, "RemoveMember", (q, by, cancel) => Done(_team.RemoveAsync(q.MemberId, by, cancel))),
        new Door("SignOut", TeamRole.Support, typeof(Nothing), (_, _, _) => Task.FromResult<object?>(new Entry(null))),
    ];

    private static async Task<object?> Done(Task work)
    {
        await work.ConfigureAwait(false);
        return new { };
    }

    private static Door Open<T>(string name, Func<T, CancellationToken, Task<object?>> run) => new(name, null, typeof(T), (q, _, cancel) => run((T)q, cancel));

    private static Door For<T>(TeamRole role, string name, Func<T, TeamMember, CancellationToken, Task<object?>> run) => new(name, role, typeof(T), (q, by, cancel) => run((T)q, by, cancel));

    private async Task AnswerAsync(HttpContext http, Door door)
    {
        http.Response.Headers.CacheControl = "no-store";
        try
        {
            // A form of another page cannot send JSON without asking first, and nobody answers that question.
            if (!http.Request.HasJsonContentType()) throw new CommandRefusedException("request.invalid", "The content type must be application/json.");
            var by = await CheckAsync(http, door).ConfigureAwait(false);
            var json = await http.Request.ReadFromJsonAsync<JsonElement>(http.RequestAborted).ConfigureAwait(false);
            var answer = await door.RunAsync(door.Read(json, ApiJson.Options), by!, http.RequestAborted).ConfigureAwait(false);
            if (answer is Entry entry)
            {
                await KeepAsync(http, entry.Code).ConfigureAwait(false);
                answer = new { };
            }

            await http.Response.WriteAsJsonAsync(answer, answer!.GetType(), ApiJson.Options, cancellationToken: http.RequestAborted).ConfigureAwait(false);
        }
        catch (CommandRefusedException refusal)
        {
            await RefuseAsync(http, refusal.Code, refusal.Message).ConfigureAwait(false);
        }
        catch (RefusedException refusal)
        {
            await RefuseAsync(http, refusal.Code, refusal.Message).ConfigureAwait(false);
        }
        catch (Exception problem) when (problem is JsonException or BadHttpRequestException)
        {
            await RefuseAsync(http, "request.invalid", "The question could not be read.").ConfigureAwait(false);
        }
        catch (Exception problem) when (!http.RequestAborted.IsCancellationRequested)
        {
            LogFailed(_log, problem, door.Name);
            await RefuseAsync(http, "engine.failed", "Something went wrong. Nothing was changed, or only a part. Look at the page again.").ConfigureAwait(false);
        }
    }

    /// <summary>Who asks, and whether they may.</summary>
    private async Task<TeamMember?> CheckAsync(HttpContext http, Door door)
    {
        if (door.Role is not { } needed)
        {
            _hourly.Require(http, "sign-in", MostSignInsInHour);
            return null;
        }

        var by = http.Request.Cookies[Cookie] is { Length: > 0 } code ? await _team.FindAsync(new SecretText(code), http.RequestAborted).ConfigureAwait(false) : null;
        if (by is null) throw new CommandRefusedException("staff.signed-out", "Sign in again.");
        return by.Role >= needed ? by : throw new CommandRefusedException("permission.missing", "Only an admin can do this.");
    }

    private async Task KeepAsync(HttpContext http, SecretText? code)
    {
        var options = new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = http.Request.IsHttps, Path = Folder, MaxAge = TeamDesk.SignInDuration };
        if (code is not null)
        {
            http.Response.Cookies.Append(Cookie, code.Reveal(), options);
            return;
        }

        if (http.Request.Cookies[Cookie] is { Length: > 0 } old) await _team.SignOutAsync(new SecretText(old), http.RequestAborted).ConfigureAwait(false);
        http.Response.Cookies.Delete(Cookie, options);
    }

    private static Task RefuseAsync(HttpContext http, string code, string message)
    {
        http.Response.StatusCode = code switch
        {
            "staff.signed-out" => StatusCodes.Status401Unauthorized,
            "permission.missing" => StatusCodes.Status403Forbidden,
            "request.invalid" => StatusCodes.Status400BadRequest,
            "request.too-often" => StatusCodes.Status429TooManyRequests,
            "engine.failed" => StatusCodes.Status500InternalServerError,
            _ => StatusCodes.Status409Conflict,
        };
        return http.Response.WriteAsJsonAsync(new { code, message }, http.RequestAborted);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "{Door} failed")]
    private static partial void LogFailed(ILogger log, Exception problem, string door);

    /// <summary>Somebody came in with this code, or went out.</summary>
    private sealed record Entry(SecretText? Code);
}
