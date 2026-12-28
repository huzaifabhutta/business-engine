using System.Text.RegularExpressions;
using Engine.Runtime.Modules;

namespace Engine.Storage.Schema;

/// <summary>
/// Keeps modules to their own tables. We write all modules ourselves, so this finds mistakes. It is no wall against an attacker.
/// </summary>
internal static partial class ModuleTableRules
{
    private static readonly HashSet<string> EngineTables =
        [.. StructureStep.Engine.SelectMany(s => TablesIn(s.Sql)), "structure_steps", "sqlite_master", "pg_catalog", "information_schema"];

    /// <summary>Turns the steps of a module into steps that can run, after checking them.</summary>
    public static IReadOnlyList<StructureStep> Check(ModuleStructure structure)
    {
        // Settings from the cloud replace the rows of a site, so its rows must be allowed to change.
        var closed = structure.SettingsTables.FirstOrDefault(t => !structure.Steps.Any(s => s.Sql.Split('\n').Any(l => l.Trim() == $"--@ open {t}")));
        if (closed is not null) throw new InvalidOperationException($"The settings table '{closed}' must be an open table of the module '{structure.Module}'.");
        return [.. structure.Steps.Select((s, i) => new StructureStep(i + 1, s.Name, CheckStep(structure.Module, s.Name, s.Sql)))];
    }

    /// <summary>The names of the tables that a module creates, in order.</summary>
    public static IEnumerable<string> TablesOf(ModuleStructure structure) => structure.Steps.SelectMany(s => TablesIn(s.Sql));

    /// <summary>Refuses SQL that leaves the module's own tables or forgets the business.</summary>
    public static void CheckUse(string module, string sql)
    {
        CheckNames(module, sql);
        if (!Use().IsMatch(sql)) throw new InvalidOperationException($"The module '{module}' can only read and change rows here: {sql}");
        if (!sql.Contains("@business", StringComparison.Ordinal))
            throw new InvalidOperationException($"The module '{module}' forgot '@business', so it would see other businesses: {sql}");
    }

    private static string CheckStep(string module, string name, string sql)
    {
        CheckNames(module, sql);
        foreach (var table in TablesIn(sql))
        {
            if (!table.StartsWith($"{module}_", StringComparison.Ordinal))
                throw new InvalidOperationException($"The table '{table}' in step '{name}' must start with '{module}_'.");
            if (!Regex.IsMatch(sql, $@"^--@ (protect|open) {table}\r?$", RegexOptions.Multiline))
                throw new InvalidOperationException($"The table '{table}' in step '{name}' needs a line '--@ open {table}' or '--@ protect {table}'.");
        }

        return sql;
    }

    private static void CheckNames(string module, string sql)
    {
        if (Word().Matches(sql).Select(m => m.Value).FirstOrDefault(EngineTables.Contains) is { } table)
            throw new InvalidOperationException($"The module '{module}' cannot use '{table}', because it belongs to the engine: {sql}");
        if (Tables().Matches(sql).Select(m => m.Groups[1].Value).FirstOrDefault(t => t.Contains('_') && !t.StartsWith($"{module}_", StringComparison.Ordinal)) is { } other)
            throw new InvalidOperationException($"The module '{module}' cannot use the table '{other}': {sql}");
    }

    private static IEnumerable<string> TablesIn(string sql) => Created().Matches(sql).Select(m => m.Groups[1].Value);

    [GeneratedRegex(@"\bCREATE TABLE (\w+)", RegexOptions.IgnoreCase)]
    private static partial Regex Created();

    [GeneratedRegex(@"\b(?:FROM|JOIN|INTO|UPDATE|TABLE)\s+(\w+)", RegexOptions.IgnoreCase)]
    private static partial Regex Tables();

    [GeneratedRegex(@"^\s*(SELECT|INSERT|UPDATE|DELETE|WITH)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Use();

    [GeneratedRegex(@"\w+")]
    private static partial Regex Word();
}
