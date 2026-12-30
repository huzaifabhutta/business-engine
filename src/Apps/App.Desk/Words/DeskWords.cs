using System.Collections.Frozen;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using App.Screens;
using Engine.Contracts.Receipts;

namespace App.Desk.Words;

/// <summary>Everything the app says, in English or Urdu. Most words are those of the browser pages.</summary>
/// <param name="businesses">The kinds of business that the app has screens for.</param>
internal sealed partial class DeskWords(IEnumerable<DeskBusiness> businesses)
{
    /// <summary>Before a device is approved, it does not know what kind of business this is.</summary>
    private static readonly FrozenDictionary<string, ScreenWord> Fallback = new Dictionary<string, ScreenWord>
    {
        ["Item"] = new("Item", "آئٹم"),
        ["Operator"] = new("Employee", "ملازم"),
        ["Site"] = new("Branch", "برانچ"),
        ["Contact"] = new("Customer", "گاہک"),
        ["Station"] = new("Counter", "کاؤنٹر"),
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<string, ScreenWord> Shared = ScreenWords.All.Concat(ReadOwn()).ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>All words by their name. A kind of business can replace a shared one.</summary>
    public IReadOnlyDictionary<string, ScreenWord> All { get; } = Join(businesses);

    /// <summary>"en" or "ur".</summary>
    public string Language { get; set; } = "en";

    /// <summary>What this kind of business calls things.</summary>
    public IReadOnlyDictionary<string, string> Labels { get; set; } = FrozenDictionary<string, string>.Empty;

    /// <summary>Whether the words read from right to left.</summary>
    public bool IsRightToLeft => Language == "ur";

    /// <summary>The words for a name.</summary>
    /// <param name="key">The name.</param>
    /// <param name="values">What to put into them.</param>
    public string this[string key, params ReadOnlySpan<(string Name, object Value)> values]
    {
        get
        {
            var known = values.ToArray().ToDictionary(v => v.Name, v => Convert.ToString(v.Value, CultureInfo.InvariantCulture)!, StringComparer.Ordinal);
            return Placeholder().Replace(In(All[key]), match =>
            {
                var name = match.Groups[1].Value;
                if (known.TryGetValue(name, out var value)) return value;
                var engineName = char.ToUpperInvariant(name[0]) + name[1..];
                var label = Labels.GetValueOrDefault(engineName) ?? In(Fallback[engineName]);
                return name == engineName ? label : label.ToLowerInvariant();
            });
        }
    }

    /// <summary>The words for a name that may have none, such as that of a report of a new module.</summary>
    public string? Find(string key) => All.ContainsKey(key) ? this[key] : null;

    /// <summary>What to say about a refusal. A new one that has no words yet is said in English.</summary>
    public string Explain(string code, string message) => All.ContainsKey($"refused:{code}") ? this[$"refused:{code}"] : message;

    /// <summary>An amount, such as "Rs 2,088" or "Rs 92.80".</summary>
    public string Rupees(decimal amount, string before = "")
    {
        var digits = decimal.Truncate(amount) == amount ? "#,0" : "#,0.00";
        var text = $"{before}{(amount < 0 ? "Rs -" : "Rs ")}{decimal.Abs(amount).ToString(digits, CultureInfo.InvariantCulture)}";

        // Between Urdu words, an amount still reads from left to right.
        return IsRightToLeft ? $"\u2066{text}\u2069" : text;
    }

    /// <summary>A quantity without zeros that say nothing.</summary>
    public static string Count(decimal quantity) => quantity.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>A day, in the order that people here write it.</summary>
    public static string Day(DateOnly day) => day.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);

    /// <summary>A time of the day.</summary>
    public static string Time(DateTime time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>A day as people type it, or null if it is none.</summary>
    public static DateOnly? ReadDay(string text) =>
        DateOnly.TryParseExact(text.Trim(), ["d-M-yyyy", "d/M/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    /// <summary>What modules know about a receipt, such as a name, or null if they know nothing.</summary>
    public string? NotesOf(IReadOnlyList<ReceiptNote> notes) => notes.Count == 0 ? null : string.Join(", ", notes.Select(n => $"{this[$"receipt.{n.Label}"]} {n.Value}"));

    /// <summary>A day and the time, as on a receipt.</summary>
    public static string DayAndTime(DateTime time) => time.ToString("dd-MM-yyyy HH:mm", CultureInfo.InvariantCulture);

    private string In(ScreenWord word) => IsRightToLeft ? word.Urdu : word.English;

    private static FrozenDictionary<string, ScreenWord> Join(IEnumerable<DeskBusiness> businesses)
    {
        var all = new Dictionary<string, ScreenWord>(Shared, StringComparer.Ordinal);
        foreach (var (key, word) in businesses.SelectMany(b => b.Words)) all[key] = word;
        return all.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static Dictionary<string, ScreenWord> ReadOwn()
    {
        using var file = Assembly.GetExecutingAssembly().GetManifestResourceStream("words.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string[]>>(file)!.ToDictionary(w => w.Key, w => new ScreenWord(w.Value[0], w.Value[1]));
    }

    [GeneratedRegex(@"\{([\w-]+)\}")]
    private static partial Regex Placeholder();
}
