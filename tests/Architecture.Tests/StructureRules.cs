using System.Text.RegularExpressions;

namespace Architecture.Tests;

/// <summary>Rules for the files that create the engine's tables. Each returns what breaks it.</summary>
internal static partial class StructureRules
{
    /// <summary>Without a business ID, a table cannot be kept apart. Tables of our own team belong to no business, and no customer reaches them.</summary>
    public static IEnumerable<string> TablesWithoutBusiness(string sql) =>
        Tables(sql).Where(t => !BusinessId().IsMatch(t.Body)).Select(t => t.Name).Except(Ours().Matches(sql).Select(m => m.Groups[1].Value));

    /// <summary>The mark decides whether rows may change, and keeps businesses apart.</summary>
    public static IEnumerable<string> TablesWithoutMark(string sql) =>
        Tables(sql).Select(t => t.Name).Except(Mark().Matches(sql).Select(m => m.Groups[1].Value));

    private static IEnumerable<(string Name, string Body)> Tables(string sql) =>
        CreateTable().Matches(sql).Select(m => (m.Groups[1].Value, m.Groups[2].Value));

    [GeneratedRegex(@"CREATE\s+TABLE\s+(?:IF\s+NOT\s+EXISTS\s+)?(\w+)\s*\((.*?)\)\s*;", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex CreateTable();

    [GeneratedRegex(@"\bbusiness_id\s+\{id\}\s+NOT\s+NULL", RegexOptions.IgnoreCase)]
    private static partial Regex BusinessId();

    [GeneratedRegex(@"^--@ (?:protect|open|ours) (\w+)\r?$", RegexOptions.Multiline)]
    private static partial Regex Mark();

    [GeneratedRegex(@"^--@ ours (\w+)\r?$", RegexOptions.Multiline)]
    private static partial Regex Ours();
}
