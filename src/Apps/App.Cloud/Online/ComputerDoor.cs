using System.Text.Json;
using App.Web;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Runtime.Json;
using Engine.Runtime.Online;
using Engine.Sync;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace App.Cloud.Online;

/// <summary>Where the computer of a branch sends the code of its owner. It has no key yet, so it is slowed down like everybody who is not signed in.</summary>
internal sealed class ComputerDoor(IEngine engine, OnlineReader reader, TimeProvider time) : IDisposable
{
    /// <summary>A person needs one or two. Whoever guesses would need more than anyone can wait for.</summary>
    internal const int MostInHour = 10;

    private const int LargestQuestion = 2_000;
    private readonly HourlyLimit _hourly = new();

    /// <summary>Answers one computer.</summary>
    /// <param name="http">The request.</param>
    /// <returns>When it was answered.</returns>
    public async Task AnswerAsync(HttpContext http)
    {
        try
        {
            _hourly.Require(http, SyncHeaders.ConnectionPath, MostInHour);
            if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size) size.MaxRequestBodySize = LargestQuestion;
            if (!http.Request.HasJsonContentType()) throw new CommandRefusedException("request.invalid", "The content type must be application/json.");
            var question = await http.Request.ReadFromJsonAsync<ConnectionQuestion>(http.RequestAborted).ConfigureAwait(false);
            if (question is not { Code: not null, Key: not null, Modules: not null }) throw new CommandRefusedException("request.invalid", "The question must have a code and a key.");

            var code = new SecretText(question.Code);
            var address = await reader.FindConnectionAsync(code, http.RequestAborted).ConfigureAwait(false);
            var context = new CommandContext(Guid.NewGuid(), address.BusinessId, address.SiteId, CloudNode.NodeId, Guid.Empty, time.GetUtcNow());
            var site = await engine.ExecuteAsync(new ConnectComputer(code, new SecretText(question.Key), question.Modules) { IsInUse = question.IsInUse, InUseBy = question.SiteId }, context, http.RequestAborted).ConfigureAwait(false);
            await http.Response.WriteAsJsonAsync(site, EngineJson.Options, http.RequestAborted).ConfigureAwait(false);
        }
        catch (CommandRefusedException refusal)
        {
            await RefuseAsync(http, refusal.Code, refusal.Message).ConfigureAwait(false);
        }
        catch (Exception problem) when (problem is JsonException or BadHttpRequestException)
        {
            await RefuseAsync(http, "request.invalid", "The question could not be read.").ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _hourly.Dispose();

    private static Task RefuseAsync(HttpContext http, string code, string message)
    {
        http.Response.StatusCode = code == "request.too-often" ? StatusCodes.Status429TooManyRequests : StatusCodes.Status409Conflict;
        return http.Response.WriteAsJsonAsync(new { code, message }, http.RequestAborted);
    }
}
