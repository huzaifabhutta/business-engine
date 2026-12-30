using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace App.Site.Logs;

/// <summary>
/// Turns one entry into a line of JSON. Nobody should log secrets or phone numbers. In case a message from elsewhere
/// contains one, everything that looks like a long number is hidden.
/// </summary>
internal static partial class LogLine
{
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Create(
        DateTimeOffset time, LogLevel level, string source, string message, IReadOnlyDictionary<string, object?> fields, Exception? problem)
    {
        var line = new Dictionary<string, object?>
        {
            ["time"] = time.UtcDateTime,
            ["level"] = level.ToString(),
            ["source"] = source,
            ["message"] = Hide(message),
        };
        foreach (var (name, value) in fields)
            line.TryAdd(JsonNamingPolicy.CamelCase.ConvertName(name), value is null or Guid or long or int or bool ? value : Hide($"{value}"));
        if (problem is not null) line["problem"] = Hide(problem.ToString());
        return JsonSerializer.Serialize(line, Options);
    }

    /// <summary>Keeps the last 3 digits, so that support can still ask "is it the number that ends in 567?".</summary>
    internal static string Hide(string text) => IdOrLongNumber().Replace(text, m => m.Groups["id"].Success ? m.Value : $"***{m.Value[^3..]}");

    /// <summary>An ID, which may look like a number, or 7 or more digits, also with spaces or dashes between them.</summary>
    [GeneratedRegex(@"(?<id>[0-9A-Fa-f]{8}(?:-[0-9A-Fa-f]{4}){3}-[0-9A-Fa-f]{12})|\+?\(?\d(?:[ ()-]{0,2}\d){6,}")]
    private static partial Regex IdOrLongNumber();
}
