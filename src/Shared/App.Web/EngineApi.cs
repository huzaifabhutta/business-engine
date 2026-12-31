using System.Text.Json;
using System.Threading.RateLimiting;
using App.Web.Answers;
using App.Web.Changes;
using App.Web.Description;
using App.Web.Identity;
using App.Web.Json;
using App.Web.Operations;
using Engine.Contracts.Commands;
using Engine.Contracts.Events;
using Engine.Contracts.Queries;
using Engine.Runtime.Commands;
using Engine.Runtime.Items.Presentation;
using Engine.Runtime.Modules;
using Engine.Runtime.Queries;
using Engine.Runtime.Security;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace App.Web;

/// <summary>The engine over HTTP, the same for a site and for the cloud.</summary>
public sealed partial class EngineApi : IDisposable
{
    private readonly ChangeSignal _signal = new();
    private readonly QueryEngine _queries;
    private readonly SiteInfoReader _sites;
    private readonly TimeProvider _time;
    private readonly ILogger _log;
    private readonly IIdentifier _identifier;
    private readonly bool _isOnline;
    private volatile bool _isClosing;
    private readonly AnswerPages _pages;
    private readonly PictureSender _pictures;
    private readonly PartitionedRateLimiter<HttpContext> _strangers = PartitionedRateLimiter.Create<HttpContext, string>(http =>
        RateLimitPartition.GetFixedWindowLimiter(
            $"{http.Connection.RemoteIpAddress}", _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));

    private readonly HourlyLimit _hourly = new();

    /// <summary>Creates the API.</summary>
    /// <param name="commands">Carries out commands.</param>
    /// <param name="queries">Answers queries.</param>
    /// <param name="database">Where devices and sign-ins are.</param>
    /// <param name="modules">The modules of the program.</param>
    /// <param name="time">The clock.</param>
    /// <param name="log">Where to write what happened.</param>
    /// <param name="online">Only in the cloud: how owners sign in there.</param>
    /// <param name="carriedOut">Hears of each command after it was saved, with its result. It must be quick and not fail.</param>
    public EngineApi(CommandEngine commands, QueryEngine queries, IEngineDatabase database, ModuleHost modules, TimeProvider time, ILogger<EngineApi> log,
        OnlineAccess? online = null, Action<CommandContext, object, object?>? carriedOut = null)
    {
        (_queries, _time, _log) = (queries, time, log);
        _isOnline = online is not null;
        _identifier = online?.Identifier ?? new Identifier(new Authenticator(database, time), time);
        _pages = new AnswerPages(time);
        _pictures = new PictureSender(new PictureReader(database));
        _sites = new SiteInfoReader(database, modules);
        Engine = new AnnouncingEngine(commands, _signal, carriedOut);
        Operations = online is null
            ? OperationList.Create(commands.Handlers, queries, Engine)
            : OperationList.CreateOnline(commands.Handlers, queries, Engine, online.CreateDoors(Engine));
    }

    /// <summary>The engine for the program itself. Commands sent here also reach the screens.</summary>
    public IEngine Engine { get; }

    /// <summary>Everything that can be reached.</summary>
    public IReadOnlyList<Operation> Operations { get; }

    /// <summary>Whether it closes soon.</summary>
    public bool IsClosing => _isClosing;

    /// <summary>Tells every open screen that it closes soon.</summary>
    public void SayClosing()
    {
        _isClosing = true;
        _signal.AnnounceAll();
    }

    /// <summary>Adds the addresses.</summary>
    /// <param name="routes">The web program.</param>
    /// <param name="stopping">Ends the open streams when the program stops.</param>
    public void Map(IEndpointRouteBuilder routes, CancellationToken stopping)
    {
        foreach (var operation in Operations) routes.MapPost(operation.Path, http => RunAsync(http, operation));
        routes.MapGet("/v1/pages/{next}", SendPageAsync);
        routes.MapGet("/v1/site", SendSiteAsync);
        routes.MapGet(PictureSender.Address, _pictures.SendAsync);

        // The cloud only hears of a change when the site has sent it, so its pages ask again now and then.
        if (!_isOnline) routes.MapGet("/v1/changes", http => SendChangesAsync(http, stopping));

        var description = JsonSerializer.SerializeToUtf8Bytes(ApiDescription.Create(Operations), ApiJson.Options);
        routes.MapGet("/v1/openapi.json", () => Results.Bytes(description, "application/json"));
        routes.MapGet("/v1/health", () => Results.Json(new { status = "ready" }));
    }

    /// <summary>Lets the program wait for the next command at a site.</summary>
    /// <param name="siteId">The site.</param>
    /// <returns>A task that ends then. Take it before reading, so that no change in between is missed.</returns>
    public Task NextChangeAsync(Guid siteId) => _signal.NextAsync(siteId);

    /// <summary>Wakes whoever waits for a change at a site, when something changed without a command.</summary>
    /// <param name="siteId">The site.</param>
    public void SayChanged(Guid siteId) => _signal.Announce(siteId);

    /// <inheritdoc/>
    public void Dispose()
    {
        _strangers.Dispose();
        _hourly.Dispose();
    }

    private Task RunAsync(HttpContext http, Operation operation) =>
        AnswerAsync(http, operation.Name, operation.Proof, operation.IsCommand, async context =>
        {
            if (!http.Request.HasJsonContentType()) throw new CommandRefusedException("request.invalid", "The content type must be application/json.");
            if (operation.MostInHour is { } most) _hourly.Require(http, operation.Name, most);
            var input = await JsonSerializer.DeserializeAsync(http.Request.Body, operation.InputType, ApiJson.Options, http.RequestAborted)
                ?? throw new CommandRefusedException("request.invalid", "The request is empty.");
            return _pages.Start(await operation.RunAsync(input, context, http.RequestAborted), context);
        });

    private Task SendPageAsync(HttpContext http) => AnswerAsync(http, "pages", ProofNeeded.Person, isCommand: false, context =>
        Task.FromResult<Answer?>(_pages.Continue((string)http.Request.RouteValues["next"]!, context)));

    private Task SendSiteAsync(HttpContext http) => AnswerAsync(http, "site", ProofNeeded.DeviceAlone, isCommand: false, async context =>
        new Answer(await _sites.ReadAsync(context.BusinessId, context.SiteId, context.DeviceId, _isOnline ? context.UserId : null, http.Request.Query["language"], http.RequestAborted), null));

    private Task SendChangesAsync(HttpContext http, CancellationToken stopping)
    {
        var after = long.TryParse(http.Request.Query["after"], out var number) && number >= 0 ? number : (long?)null;
        return AnswerAsync(http, "changes", ProofNeeded.Person, isCommand: false, async context =>
        {
            if (!http.Request.Headers.Accept.ToString().Contains("text/event-stream", StringComparison.Ordinal))
                return new Answer(await AskAsync(context, new ListChanges(after)), null);

            using var either = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, stopping);
            await new ChangeStream(_signal, () => _isClosing, _time).SendAsync(
                http.Response, context.SiteId, after,
                async query => await AskAsync(await _identifier.IdentifyAsync(http, ProofNeeded.Person, Guid.Empty), query), either.Token);
            return null;
        });

        Task<ChangeList> AskAsync(CommandContext context, ListChanges query) => _queries.AskAsync(
            query, new QueryContext(context.BusinessId, context.SiteId, context.DeviceId, context.UserId), http.RequestAborted);
    }

    /// <summary>Every request goes through here: who is it, do it, answer, and write one line in the log.</summary>
    private async Task AnswerAsync(HttpContext http, string name, ProofNeeded proof, bool isCommand, Func<CommandContext, Task<Answer?>> run)
    {
        var started = _time.GetTimestamp();
        var who = new Dictionary<string, object?>();
        using var scope = _log.BeginScope(who);
        var outcome = "done";
        try
        {
            if (proof == ProofNeeded.Nothing) RefuseTooMany(http);
            var commandId = isCommand ? Identifier.ReadCommandId(http) : Guid.Empty;
            if (isCommand) who["CommandId"] = commandId;
            var context = await _identifier.IdentifyAsync(http, proof, commandId);
            (who["SiteId"], who["DeviceId"], who["UserId"]) = (context.SiteId, context.DeviceId, context.UserId);
            if (await run(context) is { } answer) await AnswerWriter.WriteAsync(http, StatusCodes.Status200OK, answer);
        }
        catch (Exception problem) when (problem is OperationCanceledException && (http.RequestAborted.IsCancellationRequested || http.Response.HasStarted))
        {
            outcome = "stopped";
        }
        catch (Exception problem)
        {
            var refusal = AnswerWriter.Explain(problem);
            outcome = refusal.Code;
            if (refusal.Code == "engine.failed") LogFault(problem, name);
            if (!http.Response.HasStarted) await AnswerWriter.WriteAsync(http, refusal);
        }

        LogOutcome(name, outcome, (long)_time.GetElapsedTime(started).TotalMilliseconds);
    }

    private void RefuseTooMany(HttpContext http)
    {
        using var permit = _strangers.AttemptAcquire(http);
        if (!permit.IsAcquired) throw new CommandRefusedException("request.too-many", "Too many requests. Wait a minute.");
    }

    [LoggerMessage(LogLevel.Information, "{Operation} ended with {Outcome} after {Milliseconds} ms")]
    private partial void LogOutcome(string operation, string outcome, long milliseconds);

    [LoggerMessage(LogLevel.Error, "{Operation} failed")]
    private partial void LogFault(Exception problem, string operation);
}
