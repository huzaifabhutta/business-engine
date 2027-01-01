using System.Net.Sockets;
using System.Text.Json;
using App.Web.Identity;
using Engine.Core.Refusals;
using Engine.Runtime.Json;
using Engine.Storage.Backups;
using Engine.Sync;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace App.Site.Registration;

/// <summary>Addresses for the Windows app on the main computer, such as before anybody can sign in there. Nobody in the network gets an answer.</summary>
internal static class LocalDoor
{
    /// <summary>Adds one address.</summary>
    /// <param name="web">The pages of this computer.</param>
    /// <param name="method">GET or POST.</param>
    /// <param name="address">The address.</param>
    /// <param name="answer">Does the work.</param>
    public static void Add(WebApplication web, string method, string address, Func<HttpContext, CancellationToken, Task<object?>> answer) => web.MapMethods(address, [method], async http =>
    {
        http.Response.Headers.CacheControl = "no-store";
        var (status, content) = await AnswerAsync(http, answer).ConfigureAwait(false);
        http.Response.StatusCode = status;
        await http.Response.WriteAsJsonAsync(content, EngineJson.Options, http.RequestAborted).ConfigureAwait(false);
    });

    /// <summary>Reads what the app asks.</summary>
    /// <typeparam name="T">The question.</typeparam>
    /// <param name="http">The request.</param>
    /// <param name="cancel">Stops reading.</param>
    public static async Task<T> ReadAsync<T>(HttpContext http, CancellationToken cancel) =>
        await http.Request.ReadFromJsonAsync<T>(EngineJson.Options, cancel).ConfigureAwait(false) ?? throw new JsonException("The question is empty.");

    private static (int Status, object? Answer) Refuse(string code, string message) => (StatusCodes.Status409Conflict, new { code, message });

    private static async Task<(int Status, object? Answer)> AnswerAsync(HttpContext http, Func<HttpContext, CancellationToken, Task<object?>> answer)
    {
        // Other pages in the browser cannot send JSON here without being asked first, and nobody answers that question.
        if (!ThisComputer.IsAsking(http)) return Refuse("site.other-computer", "This is only possible on the computer where the engine runs.");
        if (HttpMethods.IsPost(http.Request.Method) && !http.Request.HasJsonContentType()) return Refuse("request.invalid", "The content type must be application/json.");
        try
        {
            return (StatusCodes.Status200OK, await answer(http, http.RequestAborted).ConfigureAwait(false));
        }
        catch (CloudRefusedException refusal)
        {
            return Refuse(refusal.Code, refusal.Message);
        }
        catch (RefusedException refusal)
        {
            return Refuse(refusal.Code, refusal.Message);
        }
        catch (BackupException problem)
        {
            return Refuse(problem.Code, problem.Message);
        }
        catch (JsonException)
        {
            return Refuse("request.invalid", "The question or the answer was not complete.");
        }
        catch (Exception problem) when (problem is HttpRequestException or SocketException or IOException
            || (problem is OperationCanceledException && !http.RequestAborted.IsCancellationRequested))
        {
            return Refuse("connection.no-internet", "The online service does not answer. Check the internet connection and try again.");
        }
    }
}
