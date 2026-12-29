namespace Architecture.Tests;

public sealed class TestSourceTests
{
    // Split, so that this file does not contain the addresses either.
    private static readonly string[] TaxAuthorityHosts =
        ["pral" + ".com.pk", "pra.punjab" + ".gov.pk", "kpra" + ".gov.pk", "srb" + ".gos.pk", "fbr" + ".gov.pk", "bra" + ".gob.pk",

        // The program of a tax authority listens here on the computer of a real site.
        ":" + "8524", "Service" + "Address"];

    [Fact]
    public void No_test_contains_the_address_of_a_tax_authority()
    {
        var sources = Repository.Files("tests", "*.cs").ToArray();
        Assert.NotEmpty(sources);
        Assert.All(sources, s => Assert.DoesNotContain(TaxAuthorityHosts, h => File.ReadAllText(s).Contains(h, StringComparison.OrdinalIgnoreCase)));
    }
}
