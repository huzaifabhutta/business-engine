namespace Architecture.Tests;

public sealed class CheckScriptTests
{
    [Fact]
    [Trait("Requirement", "QLT-5")]
    public void Test_runs_have_a_time_limit()
    {
        var script = Repository.Read("check.sh");
        Assert.Contains("--timeout 30s --filter-not-trait Speed=Slow", script, StringComparison.Ordinal);
        Assert.Contains("--timeout 10m", script, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Requirement", "QLT-4")]
    public void The_full_check_has_a_coverage_limit()
    {
        Assert.Contains("tools/check_coverage.py", Repository.Read("check.sh"), StringComparison.Ordinal);
        Assert.Contains("LIMIT = 95.0", Repository.Read("tools/check_coverage.py"), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Requirement", "QLT-3")]
    public void Commits_are_checked_and_plans_cannot_close_without_tests()
    {
        Assert.Contains("./check.sh", Repository.Read(".githooks/pre-commit"), StringComparison.Ordinal);
        Assert.Contains("plans/plan.py commit-msg", Repository.Read(".githooks/commit-msg"), StringComparison.Ordinal);
        Assert.Contains("no test or hand check names", Repository.Read("plans/plan.py"), StringComparison.Ordinal);
    }
}
