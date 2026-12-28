using System.Text.RegularExpressions;

namespace Architecture.Tests;

public sealed partial class RefusalTests
{
    [Fact]
    public void Every_refusal_has_a_code_in_one_fixed_style()
    {
        var codes = Repository.Files("src", "*.cs").SelectMany(f => Refusal().Matches(File.ReadAllText(f)))
            .Select(m => m.Groups[1].Value).ToArray();

        Assert.NotEmpty(codes);
        Assert.All(codes, c => Assert.Matches("^\"[a-z]+\\.[a-z]+(-[a-z]+)*\"$", c));
    }

    [GeneratedRegex(@"new RefusedException\(\s*([^,\s]+)")]
    private static partial Regex Refusal();
}
