using System.Diagnostics;
using System.Globalization;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Modules;
using Engine.Runtime.Security;
using Engine.Storage;
using Engine.Storage.Sync;
using Engine.Sync;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace App.Cloud;

/// <summary>The program that receives the records of all sites.</summary>
public sealed partial class CloudNode : IAsyncDisposable
{
    /// <summary>The most bytes of one message, compressed.</summary>
    private const int LargestRequest = 8_000_000;

    private readonly WebApplication _web;
    private readonly PostgresDatabase _database;

    private CloudNode(WebApplication web, PostgresDatabase database) => (_web, _database) = (web, database);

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
        var (database, inbox, settings) = Open(options);
        var log = web.Services.GetRequiredService<ILogger<CloudNode>>();
        web.MapPost(SyncHeaders.BatchPath, http => AnswerAsync(http, inbox, log, async sender =>
        {
            var start = Stopwatch.GetTimestamp();
            var batch = await SyncMessage.UnpackAsync(http.Request.Body, http.RequestAborted).ConfigureAwait(false);
            var answer = await inbox.ReceiveAsync(sender, batch, http.RequestAborted).ConfigureAwait(false);
            var duration = Stopwatch.GetElapsedTime(start);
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
        web.MapGet("/v1/health", () => Results.Json(new { status = "ready" }));
        await web.StartAsync(cancel).ConfigureAwait(false);
        return new CloudNode(web, database);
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
        var (database, inbox, _) = Open(options);
        await using (database.ConfigureAwait(false)) await inbox.AllowAsync(businessId, siteId, key, cancel).ConfigureAwait(false);
        return key;
    }

    /// <summary>Moves the settings of a business to the cloud. From then on its sites get them from here, and cannot change them.</summary>
    /// <param name="options">How to reach the database.</param>
    /// <param name="businessId">The business.</param>
    /// <param name="cancel">Stops the work, and leaves everything as it was.</param>
    /// <returns>True if they were managed at the site before.</returns>
    public static async Task<bool> ManageAsync(CloudNodeOptions options, Guid businessId, CancellationToken cancel = default)
    {
        var (database, _, settings) = Open(options);
        await using (database.ConfigureAwait(false)) return await settings.ManageAsync(businessId, cancel).ConfigureAwait(false);
    }

    /// <summary>Waits until someone stops the program.</summary>
    /// <returns>A task that ends then.</returns>
    public Task WaitForStopAsync() => _web.WaitForShutdownAsync();

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _web.StopAsync().ConfigureAwait(false);
        await _web.DisposeAsync().ConfigureAwait(false);
        await _database.DisposeAsync().ConfigureAwait(false);
    }

    private static (PostgresDatabase Database, CloudInbox Inbox, CloudSettings Settings) Open(CloudNodeOptions options)
    {
        // The cloud records nothing of its own yet, so its number as a computer is not kept.
        var ids = new SystemIdSource(options.Time);
        var database = new PostgresDatabase(options.Database, ids.Create(), options.Time, ids);
        var structures = new ModuleHost(options.Modules).Structures;
        return (database, new CloudInbox(database, structures, options.Time), new CloudSettings(database, structures));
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
                "sync.unknown-site" => StatusCodes.Status401Unauthorized,
                "request.invalid" => StatusCodes.Status400BadRequest,
                "sync.too-large" => StatusCodes.Status413PayloadTooLarge,
                _ => StatusCodes.Status409Conflict,
            };
            await http.Response.WriteAsJsonAsync(new { refusal.Code, refusal.Message }, http.RequestAborted).ConfigureAwait(false);
        }
    }

    private static Guid ReadId(HttpContext http, string header) => Guid.TryParse(http.Request.Headers[header], out var id) && id != Guid.Empty
        ? id
        : throw new RefusedException("request.invalid", $"The header {header} is missing.");

    [LoggerMessage(Level = LogLevel.Information, Message = "Site {Site} sent {First} to {Last} and is at {Now} after {Duration}")]
    private static partial void LogReceived(ILogger log, Guid site, long first, long last, long now, TimeSpan duration);

    [LoggerMessage(Level = LogLevel.Information, Message = "Site {Site} got {Count} settings after {After} and is at {Version}")]
    private static partial void LogSettings(ILogger log, Guid site, int count, long after, long version);

    [LoggerMessage(Level = LogLevel.Error, Message = "Site {Site} has {Count} differences to the cloud")]
    private static partial void LogDifferences(ILogger log, Guid site, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Site {Site} was refused with {Code}")]
    private static partial void LogRefused(ILogger log, Guid site, string code);
}
