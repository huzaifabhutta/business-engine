using Microsoft.AspNetCore.Http;

namespace App.Web.Answers;

/// <summary>What the caller gets instead of a result.</summary>
/// <param name="Code">Never changes, so programs can rely on it.</param>
/// <param name="Message">Explains it to a person.</param>
public sealed record Refusal(string Code, string Message)
{
    /// <summary>The HTTP status that fits. Programs should look at the code instead.</summary>
    internal int Status => Code switch
    {
        "request.not-identified" or "device.not-recognised" or "device.not-approved" or "device.blocked" or "staff.signed-out" or "staff.unknown" =>
            StatusCodes.Status401Unauthorized,
        "permission.missing" or "online.owners-only" or "support.not-allowed" or "support.only-looks" or "module.off" or "site.other-computer" => StatusCodes.Status403Forbidden,
        "request.invalid" or "request.header-missing" => StatusCodes.Status400BadRequest,
        "page.expired" => StatusCodes.Status410Gone,
        "request.too-many" => StatusCodes.Status429TooManyRequests,
        "engine.failed" => StatusCodes.Status500InternalServerError,
        _ => StatusCodes.Status409Conflict,
    };
}
