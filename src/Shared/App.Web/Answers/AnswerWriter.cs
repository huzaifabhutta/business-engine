using System.Text.Json;
using App.Web.Json;
using Engine.Contracts.Commands;
using Microsoft.AspNetCore.Http;

namespace App.Web.Answers;

/// <summary>Sends answers in the same form everywhere.</summary>
public static class AnswerWriter
{
    /// <summary>Sends a result or a refusal. It is never kept, because the next answer can be another one.</summary>
    /// <param name="http">The request.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="content">What to send.</param>
    /// <returns>A task that ends when it was sent.</returns>
    public static async Task WriteAsync(HttpContext http, int status, object content)
    {
        http.Response.StatusCode = status;
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers.XContentTypeOptions = "nosniff";
        await http.Response.WriteAsJsonAsync(content, content.GetType(), ApiJson.Options, http.RequestAborted);
    }

    /// <summary>Sends a refusal with the status that fits.</summary>
    /// <param name="http">The request.</param>
    /// <param name="refusal">The refusal.</param>
    /// <returns>A task that ends when it was sent.</returns>
    public static Task WriteAsync(HttpContext http, Refusal refusal) => WriteAsync(http, refusal.Status, refusal);

    /// <summary>Explains a problem without telling anything about the inside of the program.</summary>
    /// <param name="problem">What went wrong.</param>
    /// <returns>What the caller may know.</returns>
    public static Refusal Explain(Exception problem) => problem switch
    {
        CommandRefusedException refused => new Refusal(refused.Code, refused.Message),
        JsonException json => new Refusal("request.invalid", $"The request could not be read at {json.Path ?? "$"}."),
        BadHttpRequestException => new Refusal("request.invalid", "The request is too large or broken."),
        _ => new Refusal("engine.failed", "The action was not completed. Try again."),
    };
}
