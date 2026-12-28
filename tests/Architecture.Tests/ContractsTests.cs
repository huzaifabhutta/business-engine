using System.Text.RegularExpressions;
using Engine.Contracts.Commands;

namespace Architecture.Tests;

public sealed partial class ContractsTests
{
    private static readonly HashSet<string> Contracts =
        [.. typeof(IEngine).Assembly.GetExportedTypes().Select(t => t.Name.Split('`')[0])];

    [Fact]
    public void Every_contract_in_the_specification_exists()
    {
        var specification = Repository.Read("docs/ENGINE.md");
        var code = specification.Split("```csharp")[1].Split("```")[0];
        var specified = TypeName().Matches(code).Select(m => m.Groups[1].Value).ToArray();

        Assert.True(specified.Length > 40, $"Only {specified.Length} types were read from the specification.");
        Assert.Empty(specified.Except(Contracts));
    }

    [Fact]
    public void Each_contract_has_its_own_file()
    {
        var files = Repository.Files("src/Engine.Contracts", "*.cs").Select(Path.GetFileNameWithoutExtension);
        Assert.Equal(Contracts.Order(), files.Order());
    }

    [GeneratedRegex(@"^public (?:sealed record|enum|interface) (\w+)", RegexOptions.Multiline)]
    private static partial Regex TypeName();
}
