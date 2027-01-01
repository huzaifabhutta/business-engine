using System.Diagnostics;
using System.Globalization;
using App.Cloud.Guests;
using App.Cloud.Online;
using App.Cloud.Requests;
using App.Screens;
using App.Updates;
using App.Web;
using App.Web.Operations;
using Engine.Contracts.Security;
using Engine.Core.Licences;
using Engine.Core.Refusals;
using Engine.Runtime.Modules;
using Engine.Runtime.Online;
using Engine.Runtime.Requests;
using Engine.Runtime.Security;
using Engine.Storage;
using Engine.Storage.Sync;
using Engine.Sync;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace App.Cloud;

/// <summary>The program that receives the records of all sites.</summary>
public sealed partial class CloudNode : IAsyncDisposable
{
    /// <summary>The most bytes of one message, compressed.</summary>
    private const int LargestRequest = 8_000_000;
    private const int LongestKey = 1_000;

    private readonly WebApplication _web;
    private readonly EngineApi _api;
    private readonly PostgresDatabase _database;
    private readonly GuestDesk _guests;
    private ComputerDoor? _computers;

    private CloudNode(WebApplication web, EngineApi api, PostgresDatabase database, RequestDesk requests, GuestDesk guests) =>
        (_web, _api, _database, Requests, _guests) = (web, api, database, requests, guests);

    /// <summary>The cloud as a computer that records something. It never changes, because its records are numbered one after another.</summary>
    internal static Guid NodeId { get; } = new("c10d0000-0000-4000-8000-000000000001");

    /// <summary>What owners can do over the internet.</summary>
    internal IReadOnlyList<Operation> Operations => _api.Operations;

    /// <summary>Takes orders of customers.</summary>
    internal RequestDesk Requests { get; }

    /// <summary>Every address of the program.</summary>
    internal IReadOnlyList<RouteEndpoint> Addresses => [.. ((IEndpointRouteBuilder)_web).DataSources.SelectMany(d => d.Endpoints).OfType<RouteEndpoint>()];

    /// <summary>Where it listens.</summary>
    public Uri Address => new(_web.Urls.First());

    /// <summary>Starts to listen.</summary>
    /// <param name="options">How to start.</param>
    /// <param name="cancel">Stops the start.</param>
    /// <returns>The node. Dispose it to stop.</returns>
    public static async Task<CloudNode> StartAsync(CloudNodeOptions options, CancellationToken cancel = default)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
        builder.WebHost.UseUrls(options.Address);
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = LargestRequest;
        });
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
        var web = builder.Build();

        // The server in front of this program says who really asks. Only one on this computer is believed.
        web.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor });
        var (database, inbox, settings, copy) = Open(options);
        var log = web.Services.GetRequiredService<ILogger<CloudNode>>();
        var api = OnlineApi.Create(options, database, web.Services.GetRequiredService<ILogger<EngineApi>>());
        web.MapPost(SyncHeaders.BatchPath, http => AnswerAsync(http, inbox, log, async sender =>
        {
            var start = Stopwatch.GetTimestamp();
            var batch = await SyncMessage.UnpackAsync(http.Request.Body, http.RequestAborted).ConfigureAwait(false);
            var answer = await inbox.ReceiveAsync(sender, batch, http.RequestAborted).ConfigureAwait(false);
            var duration = Stopwatch.GetElapsedTime(start);

            // The staff wait for this. When no owner can answer, the site should hear it at once.
            if (batch.Entries.Any(e => e.Table == "owner_questions")) api.SayChanged(sender.SiteId);
            if (batch.Entries.Count > 0) LogReceived(log, sender.SiteId, batch.First, batch.Last, answer.LastNumber, duration);
            return Results.Json(answer);
        }));
        web.MapPost(SyncHeaders.ComparisonPath, http => AnswerAsync(http, inbox, log, async sender =>
        {
            var figures = await SyncMessage.UnpackComparisonAsync(http.Request.Body, http.RequestAborted).ConfigureAwait(false);
            var differences = await inbox.CompareAsync(sender, figures, http.RequestAborted).ConfigureAwait(false);
            if (differences.Count > 0) LogDifferences(log, sender.SiteId, differences.Count);
            return Results.Json(differences);
        }));
        web.MapGet(SyncHeaders.SettingsPath, http => AnswerAsync(http, inbox, log, async sender =>
        {
            var after = long.TryParse(http.Request.Query["after"], NumberStyles.None, CultureInfo.InvariantCulture, out var version)
                ? version : throw new RefusedException("request.invalid", "The question must say after which version.");
            var download = await settings.ReadAsync(sender, after, http.RequestAborted).ConfigureAwait(false)
                ?? throw new RefusedException("settings.managed-at-site", "This business still changes its settings at the site.");
            LogSettings(log, sender.SiteId, download.Rows.Count, after, download.Version);
            return Results.Bytes(SyncMessage.Pack(download), "application/gzip");
        }));
        web.MapGet(SyncHeaders.RecordsPath, http => AnswerAsync(http, inbox, log, async sender =>
        {
            var table = http.Request.Query["table"].ToString();
            var rows = await copy.ReadAsync(sender, table, http.Request.Query["after"], http.RequestAborted).ConfigureAwait(false);
            LogCopied(log, sender.SiteId, rows.Rows.Count, table);
            return Results.Bytes(SyncMessage.Pack(rows), "application/gzip");
        }));
        web.MapGet(SyncHeaders.UpdatePath, http => AnswerAsync(http, inbox, log, async sender =>
        {
            var signed = options.Releases is { } shelf ? await shelf.FindAsync(sender.SiteId, ReadProgram(http), ReadWord(http, "kind"), http.RequestAborted).ConfigureAwait(false) : null;
            return Results.Text(signed ?? string.Empty, "application/json");
        }));
        web.MapGet(SyncHeaders.UpdateFilePath, http => AnswerAsync(http, inbox, log, async sender =>
        {
            var version = ReadWord(http, "version");
            var file = options.Releases is { } shelf ? await shelf.FindFileAsync(sender.SiteId, ReadProgram(http), ReadWord(http, "kind"), version, http.RequestAborted).ConfigureAwait(false) : null;
            if (file is null) throw new RefusedException("update.not-offered", "This version is no longer offered to this site.");
            LogUpdate(log, sender.SiteId, version);
            return Results.File(file, "application/zip", enableRangeProcessing: true);
        }));
        var licences = new CloudLicences(database, options.LicenceKey, options.Time);
        web.MapPost(SyncHeaders.LicencePath, http => AnswerAsync(http, inbox, log, async sender =>
        {
            var licence = await licences.RenewAsync(sender, await ReadShortAsync(http).ConfigureAwait(false), http.RequestAborted).ConfigureAwait(false);
            LogLicence(log, sender.SiteId);
            return Results.Text(licence);
        }));
        var recoveryKeys = new CloudRecoveryKeys(database, OnlineApi.CreateBox(options), options.Time);
        web.MapPost(SyncHeaders.RecoveryKeyPath, http => AnswerAsync(http, inbox, log, async sender =>
        {
            await recoveryKeys.KeepAsync(sender, await ReadShortAsync(http).ConfigureAwait(false), http.RequestAborted).ConfigureAwait(false);
            return Results.Text(string.Empty);
        }));
        api.Map(web, web.Lifetime.ApplicationStopping);
        var computers = new ComputerDoor(api.Engine, OnlineApi.CreateReader(options, database), options.Time);
        web.MapPost(SyncHeaders.ConnectionPath, computers.AnswerAsync);
        var requests = new RequestDesk(new CloudRequests(database, options.Time), new RequestReader(database, options.Time), api, options.Time, options.RequestHold);
        web.MapPost(SyncHeaders.RequestsPath, http => AnswerAsync(http, inbox, log, async sender =>
        {
            var question = await SyncMessage.UnpackQuestionAsync(http.Request.Body, http.RequestAborted).ConfigureAwait(false);

            // A program that stops does not wait until the site has heard something.
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, web.Lifetime.ApplicationStopping);
            return Results.Bytes(SyncMessage.Pack(await requests.AnswerAsync(sender, question, stop.Token).ConfigureAwait(false)), "application/gzip");
        }));
        var pages = BusinessPages.Find(options.Modules.Select(m => (m.Name, m.GetType().Assembly)));
        var guests = new GuestDesk(database, options.Time, new ModuleHost(options.Modules), requests, pages);
        new GuestApi(guests, log).Map(web);
        ScreenPages.MapForOwners(web, pages, options.Kinds.ToDictionary(k => k.Module.Name, k => k.Product));
        ScreenPages.MapForGuests(web);
        await web.StartAsync(cancel).ConfigureAwait(false);
        return new CloudNode(web, api, database, requests, guests) { _computers = computers };
    }

    /// <summary>Reads a key. All of them are short, and whoever sends more is not one of the sites.</summary>
    private static async Task<string> ReadShortAsync(HttpContext http)
    {
        using var reader = new StreamReader(http.Request.Body);
        var text = new char[LongestKey];
        return new string(text, 0, await reader.ReadBlockAsync(text, http.RequestAborted).ConfigureAwait(false));
    }

    /// <summary>Lets a site send its records.</summary>
    /// <param name="options">How to reach the database.</param>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The key of the site. It is not saved anywhere, so nobody can read it again.</returns>
    public static async Task<SecretText> AllowAsync(CloudNodeOptions options, Guid businessId, Guid siteId, CancellationToken cancel = default)
    {
        var key = LongSecret.Create(new SystemSecretSource());
        var (database, inbox, _, _) = Open(options);
        await using (database.ConfigureAwait(false)) await inbox.AllowAsync(businessId, siteId, key, cancel).ConfigureAwait(false);
        return key;
    }

    /// <summary>Lets another computer take the place of the one that a site had. The old one is refused from now on.</summary>
    /// <param name="options">How to reach the database.</param>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="cancel">Stops the work, and leaves everything as it was.</param>
    /// <returns>What the new computer asks for. It is not saved anywhere, so nobody can read it again.</returns>
    public static async Task<ReplacementCode> ReplaceAsync(CloudNodeOptions options, Guid businessId, Guid siteId, CancellationToken cancel = default)
    {
        var code = new ReplacementCode(businessId, siteId, LongSecret.Create(new SystemSecretSource()));
        var (database, _, _, copy) = Open(options);
        await using (database.ConfigureAwait(false)) await copy.ReplaceAsync(businessId, siteId, code.Key, cancel).ConfigureAwait(false);
        return code;
    }

    /// <summary>Tells support how all sites are.</summary>
    /// <param name="options">How to reach the database, as the user that owns the tables.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>What to print.</returns>
    public static async Task<string> DescribeSitesAsync(CloudNodeOptions options, CancellationToken cancel = default)
    {
        var (database, _, _, _) = Open(options);
        await using (database.ConfigureAwait(false))
            return SiteWords.Describe(await new SiteList(database).ReadAsync(cancel).ConfigureAwait(false), options.Time.GetUtcNow());
    }

    /// <summary>Moves the settings of a business to the cloud. From then on its sites get them from here, and cannot change them.</summary>
    /// <param name="options">How to reach the database.</param>
    /// <param name="businessId">The business.</param>
    /// <param name="cancel">Stops the work, and leaves everything as it was.</param>
    /// <returns>True if they were managed at the site before.</returns>
    public static async Task<bool> ManageAsync(CloudNodeOptions options, Guid businessId, CancellationToken cancel = default)
    {
        var (database, _, settings, _) = Open(options);
        await using (database.ConfigureAwait(false)) return await settings.ManageAsync(businessId, cancel).ConfigureAwait(false);
    }

    /// <summary>Notes what was agreed about the licence of a site. Its computer gets it with the next renewal, within a day.</summary>
    /// <param name="options">How to reach the database.</param>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="change">What changes.</param>
    /// <param name="cancel">Stops the work, and leaves everything as it was.</param>
    /// <returns>What is agreed now.</returns>
    public static async Task<LicenceTerms> ChangeLicenceAsync(
        CloudNodeOptions options, Guid businessId, Guid siteId, ChangeLicence change, CancellationToken cancel = default)
    {
        var (database, _, _, _) = Open(options);
        await using (database.ConfigureAwait(false))
            return await OnlineApi.ChangeLicenceAsync(options, database, businessId, siteId, change, NullLogger.Instance, cancel).ConfigureAwait(false);
    }

    /// <summary>Lets an owner join over the internet, or again after they lost their phone.</summary>
    /// <param name="options">How to reach the database.</param>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">One of its sites.</param>
    /// <param name="ownerName">Their name in the staff list of that site.</param>
    /// <param name="cancel">Stops the work, and leaves everything as it was.</param>
    /// <returns>What comes after the address of the cloud in the link that is sent to them.</returns>
    public static async Task<string> InviteAsync(
        CloudNodeOptions options, Guid businessId, Guid siteId, string ownerName, CancellationToken cancel = default)
    {
        var (database, _, _, _) = Open(options);
        await using (database.ConfigureAwait(false))
            return (await OnlineApi.InviteAsync(options, database, businessId, siteId, ownerName, NullLogger.Instance, cancel).ConfigureAwait(false)).Link;
    }

    /// <summary>Waits until someone stops the program.</summary>
    /// <returns>A task that ends then.</returns>
    public Task WaitForStopAsync() => _web.WaitForShutdownAsync();

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _web.StopAsync().ConfigureAwait(false);
        await _web.DisposeAsync().ConfigureAwait(false);
        _api.Dispose();
        _guests.Dispose();
        _computers?.Dispose();
        await _database.DisposeAsync().ConfigureAwait(false);
    }

    private static (PostgresDatabase Database, CloudInbox Inbox, CloudSettings Settings, CloudCopy Copy) Open(CloudNodeOptions options)
    {
        var ids = new SystemIdSource(options.Time);
        var database = new PostgresDatabase(options.Database, NodeId, options.Time, ids);
        var structures = new ModuleHost(options.Modules).Structures;
        return (database, new CloudInbox(database, structures, options.Time), new CloudSettings(database, structures), new CloudCopy(database, structures));
    }

    private static async Task AnswerAsync(HttpContext http, CloudInbox inbox, ILogger log, Func<SyncIdentity, Task<IResult>> work)
    {
        try
        {
            var sender = new SyncIdentity(
                ReadId(http, SyncHeaders.BusinessId), ReadId(http, SyncHeaders.SiteId), ReadId(http, SyncHeaders.NodeId),
                new SecretText(http.Request.Headers[SyncHeaders.SiteKey].ToString()));

            // Nobody without a key may make the cloud unpack anything.
            await inbox.CheckSenderAsync(sender, http.RequestAborted).ConfigureAwait(false);
            var answer = await work(sender).ConfigureAwait(false);
            await answer.ExecuteAsync(http).ConfigureAwait(false);
        }
        catch (RefusedException refusal)
        {
            // Only a real ID, so that a stranger cannot write lines into the log.
            _ = Guid.TryParse(http.Request.Headers[SyncHeaders.SiteId], out var site);
            LogRefused(log, site, refusal.Code);
            http.Response.StatusCode = refusal.Code switch
            {
                "sync.unknown-site" or "sync.replaced" => StatusCodes.Status401Unauthorized,
                "request.invalid" => StatusCodes.Status400BadRequest,
                "sync.too-large" => StatusCodes.Status413PayloadTooLarge,
                _ => StatusCodes.Status409Conflict,
            };
            await http.Response.WriteAsJsonAsync(new { refusal.Code, refusal.Message }, http.RequestAborted).ConfigureAwait(false);
        }
    }

    private static string ReadWord(HttpContext http, string name) => http.Request.Query[name].ToString();

    /// <summary>Which program asks. One from before there were several does not say it.</summary>
    private static string ReadProgram(HttpContext http) => ReadWord(http, "program") is { Length: > 0 } program ? program : ThisProgram.First;

    private static Guid ReadId(HttpContext http, string header) => Guid.TryParse(http.Request.Headers[header], out var id) && id != Guid.Empty
        ? id
        : throw new RefusedException("request.invalid", $"The header {header} is missing.");

    [LoggerMessage(Level = LogLevel.Information, Message = "Site {Site} sent {First} to {Last} and is at {Now} after {Duration}")]
    private static partial void LogReceived(ILogger log, Guid site, long first, long last, long now, TimeSpan duration);

    [LoggerMessage(Level = LogLevel.Information, Message = "Site {Site} got {Count} settings after {After} and is at {Version}")]
    private static partial void LogSettings(ILogger log, Guid site, int count, long after, long version);

    [LoggerMessage(Level = LogLevel.Information, Message = "Site {Site} got {Count} rows of {Table} for another computer")]
    private static partial void LogCopied(ILogger log, Guid site, int count, string table);

    [LoggerMessage(Level = LogLevel.Information, Message = "Site {Site} gets version {Version}")]
    private static partial void LogUpdate(ILogger log, Guid site, string version);

    [LoggerMessage(Level = LogLevel.Information, Message = "Site {Site} got a licence")]
    private static partial void LogLicence(ILogger log, Guid site);

    [LoggerMessage(Level = LogLevel.Error, Message = "Site {Site} has {Count} differences to the cloud")]
    private static partial void LogDifferences(ILogger log, Guid site, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Site {Site} was refused with {Code}")]
    private static partial void LogRefused(ILogger log, Guid site, string code);
}
