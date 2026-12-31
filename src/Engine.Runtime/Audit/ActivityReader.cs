using System.Text.Json;
using System.Text.RegularExpressions;
using Engine.Contracts.Activity;

namespace Engine.Runtime.Audit;

/// <summary>Finds in the details of an entry what a person wants to know. Each command writes its own, so nothing here knows their form.</summary>
internal static partial class ActivityReader
{
    private const int LongestText = 200;

    /// <summary>What says the most about a part that is only there before or only there now.</summary>
    private static readonly string[] MainFigures = ["quantity", "price", "cost", "amount"];

    /// <summary>Reads the details.</summary>
    /// <param name="detailsJson">As they stand in the log.</param>
    /// <returns>What changed when the entry says what was before, and otherwise everything in it. IDs are left out.</returns>
    public static IReadOnlyList<ActivityFact> Read(string detailsJson)
    {
        using var document = JsonDocument.Parse(detailsJson);
        var facts = new List<ActivityFact>();
        var root = document.RootElement;
        if (Find(root, "what") is { ValueKind: JsonValueKind.Object } what) root = what;
        if (root.ValueKind != JsonValueKind.Object) return facts;

        string[] sides = root.TryGetProperty("before", out _) && (root.TryGetProperty("after", out _) || root.TryGetProperty("now", out _)) ? ["before", "after", "now"] : [];
        if (sides.Length > 0) Compare("value", null, Find(root, "before"), Find(root, "after") ?? Find(root, "now"), facts);
        foreach (var property in root.EnumerateObject().Where(p => !sides.Contains(p.Name))) Compare(property.Name, null, null, Something(property.Value), facts);
        return facts;
    }

    /// <summary>Finds a value at the top, or in what was before or is now.</summary>
    /// <returns>The text, or null.</returns>
    public static string? FindText(string detailsJson, string name)
    {
        using var document = JsonDocument.Parse(detailsJson);
        var root = document.RootElement;
        if (Find(root, "what") is { ValueKind: JsonValueKind.Object } what) root = what;
        return new[] { root, Find(root, "after"), Find(root, "now"), Find(root, "before") }
            .Select(e => e is { } one && Find(one, name) is { ValueKind: JsonValueKind.String } text ? text.GetString() : null).FirstOrDefault(t => t is not null);
    }

    private static void Compare(string name, string? of, JsonElement? before, JsonElement? now, List<ActivityFact> facts)
    {
        switch ((now ?? before)?.ValueKind)
        {
            case null:
                break;
            case JsonValueKind.Object:
                foreach (var property in Names(before).Union(Names(now))) Compare(property, of, Find(before, property), Find(now, property), facts);
                break;
            case JsonValueKind.Array:
                CompareLists(name, of, Items(before), Items(now), facts);
                break;
            default:
                var (old, current) = (TextOf(before), TextOf(now));
                if (Exact(old) != Exact(current) && !IsId(old) && !IsId(current)) facts.Add(new ActivityFact(name, of, old, current));
                break;
        }
    }

    private static void CompareLists(string name, string? of, JsonElement[] before, JsonElement[] now, List<ActivityFact> facts)
    {
        var (old, current) = (ByKey(before), ByKey(now));
        foreach (var key in old.Keys.Union(current.Keys))
        {
            JsonElement? was = old.TryGetValue(key, out var o) ? o : null;
            JsonElement? now1 = current.TryGetValue(key, out var c) ? c : null;
            var part = TextOf(Find(now1 ?? was, "name")) ?? of;
            var main = was is null || now1 is null ? MainFigures.FirstOrDefault(f => Find(was ?? now1, f) is not null) : null;
            if (main is not null) facts.Add(new ActivityFact(main, part, TextOf(Find(was, main)), TextOf(Find(now1, main))));
            else Compare(name, part, was, now1, facts);
        }
    }

    private static Dictionary<string, JsonElement> ByKey(JsonElement[] items)
    {
        var all = new Dictionary<string, JsonElement>();
        for (var i = 0; i < items.Length; i++) all.TryAdd(KeyOf(items[i]) ?? $"{i}", items[i]);
        return all;
    }

    /// <summary>The same part has the same ID or name before and now, wherever it stands in the list.</summary>
    private static string? KeyOf(JsonElement item) => item.ValueKind != JsonValueKind.Object
        ? TextOf(item)
        : item.EnumerateObject().Where(p => p.Name.EndsWith("Id", StringComparison.Ordinal)).Select(p => TextOf(p.Value)).FirstOrDefault(IsId) ?? TextOf(Find(item, "name"));

    private static IEnumerable<string> Names(JsonElement? element) => element is { ValueKind: JsonValueKind.Object } one ? one.EnumerateObject().Select(p => p.Name) : [];

    private static JsonElement[] Items(JsonElement? element) => element is { ValueKind: JsonValueKind.Array } list ? [.. list.EnumerateArray()] : [];

    private static JsonElement? Find(JsonElement? element, string name) =>
        element is { ValueKind: JsonValueKind.Object } one && one.TryGetProperty(name, out var found) ? Something(found) : null;

    private static JsonElement? Something(JsonElement value) => value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : value;

    private static string? TextOf(JsonElement? value) => value switch
    {
        null => null,
        { ValueKind: JsonValueKind.String } text => Shorten(text.GetString()!),
        { ValueKind: JsonValueKind.True } => "true",
        { ValueKind: JsonValueKind.False } => "false",
        { } other => Shorten(other.GetRawText()),
    };

    private static string Shorten(string text) => text.Length <= LongestText ? text : $"{text[..LongestText]}…";

    /// <summary>1800 and 1800.00 are the same.</summary>
    private static string? Exact(string? text) => text is not null && Amount().IsMatch(text) ? text.TrimEnd('0').TrimEnd('.') : text;

    private static bool IsId(string? text) => Guid.TryParse(text, out _);

    [GeneratedRegex(@"^-?[0-9]+\.[0-9]+$")]
    private static partial Regex Amount();
}
