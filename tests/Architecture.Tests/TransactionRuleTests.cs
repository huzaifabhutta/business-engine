namespace Architecture.Tests;

public sealed class TransactionRuleTests
{
    /// <summary>Everything that runs while a transaction is open.</summary>
    public static TheoryData<string> LibrariesInsideTransactions =>
    [
        .. Directory.EnumerateFiles(AppContext.BaseDirectory, "*.dll").Select(f => Path.GetFileName(f))
            .Where(f => f is "Engine.Core.dll" or "Engine.Contracts.dll" or "Engine.Runtime.dll" or "Engine.Storage.dll"
                || (f.StartsWith("Modules.", StringComparison.Ordinal) && !f.Contains("Sample", StringComparison.Ordinal))),
    ];

    [Fact]
    public void Only_the_command_engine_starts_a_transaction()
    {
        var users = Repository.Files("src", "*.cs").Where(f => File.ReadAllText(f).Contains(".BeginAsync(", StringComparison.Ordinal));
        Assert.Equal(["CommandEngine.cs"], users.Select(Path.GetFileName));
    }

    /// <summary>A real sale must survive a power cut.</summary>
    [Fact]
    public void Only_the_invented_weeks_of_the_demonstration_do_not_wait_for_the_disk()
    {
        var users = Repository.Files("src", "*.cs").Where(f => File.ReadAllText(f).Contains("WaitsForDisk = false", StringComparison.Ordinal));
        Assert.Equal(["Demonstration.cs"], users.Select(Path.GetFileName));
    }

    [Theory]
    [MemberData(nameof(LibrariesInsideTransactions))]
    public void Nothing_inside_a_transaction_uses_the_network(string file) =>
        Assert.DoesNotContain(
            AssemblyFacts.Read(Path.Combine(AppContext.BaseDirectory, file)).UsedTypes,
            t => t.StartsWith("System.Net.", StringComparison.Ordinal));

    [Fact]
    public void Modules_cannot_reach_the_engines_tables() =>
        Assert.DoesNotContain(
            AssemblyFacts.Read(Path.Combine(AppContext.BaseDirectory, "Engine.Contracts.dll")).UsedTypes,
            t => t.StartsWith("System.Data.", StringComparison.Ordinal));
}
