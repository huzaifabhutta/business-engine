using System.Text.RegularExpressions;

namespace Architecture.Tests;

/// <summary>Each rule returns what breaks it, so an empty list means the library is fine.</summary>
internal static partial class ArchitectureRules
{
    private static readonly string[] ClockAndRandom =
    [
        "System.DateTime.get_Now", "System.DateTime.get_UtcNow", "System.DateTime.get_Today",
        "System.DateTimeOffset.get_Now", "System.DateTimeOffset.get_UtcNow", "System.TimeProvider.get_System",
        "System.Guid.NewGuid", "System.Random.get_Shared", "System.Random..ctor",
    ];

    private static readonly string[] OutsideWorld =
        ["System.IO.", "System.Net.", "System.Data.", "Microsoft.", "Npgsql.", "System.Environment", "System.Console", "System.Diagnostics.Process"];

    private static readonly HashSet<string> DomainWords =
        [.. Repository.Read("tests/Architecture.Tests/domain-words.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries)];

    /// <summary>The engine never knows its modules or connectors, and these never know each other.</summary>
    public static IEnumerable<string> ForbiddenReferences(AssemblyFacts library) => library.Name.Split('.')[0] switch
    {
        "Engine" => library.References.Where(r => !IsAllowedForEngine(r)),
        "Modules" or "Connectors" => library.References.Where(r => IsOurs(r) && r != "Engine.Contracts"),
        _ => [],
    };

    /// <summary>Time and IDs are passed in, so rules can be tested and repeated.</summary>
    public static IEnumerable<string> UsesOfClockOrRandom(AssemblyFacts library) => library.UsedMembers.Intersect(ClockAndRandom);

    /// <summary>Only storage creates IDs. Everything else asks for them.</summary>
    public static IEnumerable<string> CreatesIds(AssemblyFacts library) => library.UsedMembers.Where(m => m == "System.Guid.CreateVersion7");

    /// <summary>Rules do not touch files, networks, databases or the computer they run on.</summary>
    public static IEnumerable<string> UsesOfOutsideWorld(AssemblyFacts library) =>
        library.UsedTypes.Where(t => OutsideWorld.Any(o => t.StartsWith(o, StringComparison.Ordinal))
            && !t.StartsWith("Microsoft.CodeAnalysis.", StringComparison.Ordinal));

    /// <summary>Modules are built and shipped with the program. Nothing fetches code from a file while it runs.</summary>
    public static IEnumerable<string> LoadsCode(AssemblyFacts library) => library.UsedMembers.Where(m =>
        m.StartsWith("System.Reflection.Assembly.Load", StringComparison.Ordinal) || m.StartsWith("System.Runtime.Loader.", StringComparison.Ordinal)
        || m.StartsWith("System.Activator.CreateInstance", StringComparison.Ordinal));

    /// <summary>Money and quantities are never approximate.</summary>
    public static IEnumerable<string> ApproximateNumbers(AssemblyFacts library) =>
        library.SignatureTypes.Intersect(["Double", "Single"]);

    /// <summary>The engine works for every kind of business, so it has no word that belongs to one.</summary>
    public static IEnumerable<string> DomainWordsIn(AssemblyFacts library) => WordsIn(library.DeclaredNames.Concat(library.Texts));

    public static IEnumerable<string> WordsIn(IEnumerable<string> texts) =>
        texts.SelectMany(t => Word().Matches(t)).Select(m => m.Value.ToLowerInvariant()).Distinct()
            .Where(w => DomainWords.Contains(w) || (w.EndsWith('s') && DomainWords.Contains(w[..^1])));

    private static bool IsAllowedForEngine(string reference) => !IsOurs(reference) || reference.StartsWith("Engine.", StringComparison.Ordinal);

    private static bool IsOurs(string reference) => reference.Split('.')[0] is "Engine" or "Modules" or "Connectors" or "App";

    [GeneratedRegex("[A-Z]?[a-z]+|[A-Z]+(?![a-z])")]
    private static partial Regex Word();
}
