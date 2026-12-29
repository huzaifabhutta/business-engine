namespace App.Desk.Connection;

/// <summary>The site said no.</summary>
/// <param name="code">The fixed code.</param>
/// <param name="message">Why, in English.</param>
/// <param name="details">The whole answer.</param>
internal sealed class SiteRefusedException(string code, string message, System.Text.Json.Nodes.JsonObject details) : Exception(message)
{
    public string Code { get; } = code;

    public System.Text.Json.Nodes.JsonObject Details { get; } = details;
}
