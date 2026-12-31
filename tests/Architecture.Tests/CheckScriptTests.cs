namespace Architecture.Tests;

public sealed class CheckScriptTests
{
    [Fact]
    public void Test_runs_have_a_time_limit()
    {
        var script = Repository.Read("check.sh");
        Assert.Contains("--timeout 30s --filter-not-trait Speed=Slow", script, StringComparison.Ordinal);
        Assert.Contains("--timeout 10m", script, StringComparison.Ordinal);
    }

    /// <summary>A test that is only left out would not be noticed.</summary>
    [Fact]
    public void Speed_is_measured_alone_and_only_in_the_full_check()
    {
        var script = Repository.Read("check.sh");
        Assert.Contains("--max-parallel-test-modules 4 --timeout 10m --filter-not-trait Speed=Measured", script, StringComparison.Ordinal);
        Assert.Contains("--max-parallel-test-modules 1 --timeout 10m --filter-trait Speed=Measured", script, StringComparison.Ordinal);

        const string Mark = "[Trait(\"Speed\", \"Measured\")]";
        var files = Repository.Files("tests", "*Tests.cs").Where(f => Path.GetFileName(f) != "CheckScriptTests.cs").ToArray();
        const string Slow = "[Trait(\"Speed\", \"Slow\")]";
        Assert.All(
            files.Where(f => f.EndsWith("SpeedTests.cs", StringComparison.Ordinal) || Count(f, Mark) > 1), f => Assert.Equal(Count(f, Slow), Count(f, Mark)));

        static int Count(string file, string text) => File.ReadAllText(file).Split(text).Length;
    }

    [Fact]
    public void The_full_check_has_a_coverage_limit()
    {
        Assert.Contains("tools/check_coverage.py", Repository.Read("check.sh"), StringComparison.Ordinal);
        Assert.Contains("LIMIT = 95.0", Repository.Read("tools/check_coverage.py"), StringComparison.Ordinal);
    }

    [Fact]
    public void Commits_are_checked_and_plans_cannot_close_without_tests()
    {
        Assert.Contains("./check.sh", Repository.Read(".githooks/pre-commit"), StringComparison.Ordinal);
        Assert.Contains("plans/plan.py commit-msg", Repository.Read(".githooks/commit-msg"), StringComparison.Ordinal);
        Assert.Contains("no test or hand check names", Repository.Read("plans/plan.py"), StringComparison.Ordinal);
    }
}
