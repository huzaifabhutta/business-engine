using System.Diagnostics;
using System.Text.Json;
using App.Web.Answers;
using App.Web.Json;
using Engine.Contracts.Commands;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace App.Cloud.Guests;

/// <summary>The addresses for guests. They have no account, so nothing else of the cloud is reached from here.</summary>
/// <param name="desk">Does the work.</param>
/// <param name="log">Where to write what happened, without anything that a phone sent.</param>
internal sealed partial class GuestApi(GuestDesk desk, ILogger log)
{
    /// <summary>Where all addresses begin.</summary>
    public const string Path = "/v1/guest";

    /// <summary>The largest order is much smaller.</summary>
    private const int LargestRequest = 100_000;

    public void Map(IEndpointRouteBuilder routes)
    {
        Add<GuestQuestion>("catalog", async (question, cancel) => await desk.ReadCatalogAsync(question, cancel).ConfigureAwait(false));
        Add<GuestQuestion>("state", async (question, cancel) => await desk.ReadStateAsync(question, cancel).ConfigureAwait(false));
        Add<GuestBasket>("price", async (basket, cancel) => await desk.PriceAsync(basket, cancel).ConfigureAwait(false));
        Add<GuestOrder>("order", async (order, cancel) => await desk.OrderAsync(order, cancel).ConfigureAwait(false));
        Add<GuestWithdrawal>("withdraw", async (withdrawal, cancel) => await desk.WithdrawAsync(withdrawal, cancel).ConfigureAwait(false));
        Add<GuestCall>("call", async (call, cancel) => await desk.CallAsync(call, cancel).ConfigureAwait(false));

        void Add<T>(string name, Func<T, CancellationToken, Task<object>> work)
            where T : class => routes.MapPost($"{Path}/{name}", http => AnswerAsync(http, name, work)).WithMetadata(new RequestLimit());
    }

    private async Task AnswerAsync<T>(HttpContext http, string name, Func<T, CancellationToken, Task<object>> work)
        where T : class
    {
        var (start, outcome) = (Stopwatch.GetTimestamp(), "done");
        try
        {
            if (!http.Request.HasJsonContentType()) throw new CommandRefusedException("request.invalid", "The content type must be application/json.");
            var question = await JsonSerializer.DeserializeAsync<T>(http.Request.Body, ApiJson.Options, http.RequestAborted).ConfigureAwait(false)
                ?? throw new CommandRefusedException("request.invalid", "The request is empty.");
            var answer = await work(question, http.RequestAborted).ConfigureAwait(false);
            await AnswerWriter.WriteAsync(http, StatusCodes.Status200OK, answer).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
        {
            outcome = "stopped";
        }
        catch (Exception problem)
        {
            var refusal = AnswerWriter.Explain(problem);
            outcome = refusal.Code;
            if (refusal.Code == "engine.failed") LogFault(problem, name);
            if (!http.Response.HasStarted) await AnswerWriter.WriteAsync(http, refusal).ConfigureAwait(false);
        }

        LogOutcome(name, outcome, (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    [LoggerMessage(LogLevel.Information, "Guest {Operation} ended with {Outcome} after {Milliseconds} ms")]
    private partial void LogOutcome(string operation, string outcome, long milliseconds);

    [LoggerMessage(LogLevel.Error, "Guest {Operation} failed")]
    private partial void LogFault(Exception problem, string operation);

    private sealed class RequestLimit : Microsoft.AspNetCore.Http.Metadata.IRequestSizeLimitMetadata
    {
        public long? MaxRequestBodySize => LargestRequest;
    }
}
