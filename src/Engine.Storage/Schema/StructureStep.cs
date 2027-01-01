using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Engine.Storage.Sql;

namespace Engine.Storage.Schema;

/// <summary>One numbered change of the database structure.</summary>
/// <param name="Number">1 for the first.</param>
/// <param name="Name">What it does.</param>
/// <param name="Sql">Standard SQL with {id} for the ID type, and the marks "--@ protect", "--@ open", "--@ kept" and "--@ dated" before table names. "--@ listed" lets the owner of the database read a table of all businesses. "--@ sought" is followed by a table and a column.</param>
internal sealed partial record StructureStep(int Number, string Name, string Sql)
{
    /// <summary>Notices when a step is edited after it was used.</summary>
    public string Checksum => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Sql)));

    /// <summary>The engine's own steps, from the files in this folder.</summary>
    public static IReadOnlyList<StructureStep> Engine { get; } = ReadEmbedded(string.Empty);

    /// <summary>The tables of our own team. Only the online database has them.</summary>
    public static IReadOnlyList<StructureStep> Team { get; } = ReadEmbedded("team/");

    /// <summary>The SQL for one kind of database.</summary>
    public string For(SqlDialect dialect) => Mark().Replace(
        Sql.Replace("{id}", dialect.IdType, StringComparison.Ordinal),
        m => m.Groups[1].Value switch
        {
            "protect" => dialect.Protect(m.Groups[2].Value),
            "open" => dialect.Open(m.Groups[2].Value),
            "kept" => dialect.Keep(m.Groups[2].Value),
            "dated" => dialect.Dated(m.Groups[2].Value),
            "listed" => dialect.List(m.Groups[2].Value),
            "ours" => dialect.Ours(m.Groups[2].Value),
            "lasting" => dialect.Lasting(m.Groups[2].Value),
            _ => dialect.Sought(m.Groups[2].Value, m.Groups[3].Value),
        });

    private static StructureStep[] ReadEmbedded(string folder)
    {
        var assembly = typeof(StructureStep).Assembly;
        return
        [
            .. assembly.GetManifestResourceNames().Where(r => folder.Length > 0 ? r.StartsWith(folder, StringComparison.Ordinal) : !r.Contains('/', StringComparison.Ordinal)).Order(StringComparer.Ordinal).Select((resource, index) =>
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);
                var parts = resource[folder.Length..].Split('-', 2);
                var number = int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
                if (number != index + 1) throw new InvalidOperationException($"Structure step {index + 1} is missing.");
                return new StructureStep(number, parts[1], reader.ReadToEnd());
            }),
        ];
    }

    [GeneratedRegex(@"^--@ (protect|open|kept|dated|listed|sought|ours|lasting) (\w+)(?: (\w+))?\r?$", RegexOptions.Multiline)]
    private static partial Regex Mark();
}
