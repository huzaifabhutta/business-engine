using Engine.Core.Health;
using Engine.Core.Licences;

namespace Engine.Core.Tests.Health;

public sealed class SiteConditionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 9, 0, 0, TimeSpan.Zero);
    private static readonly ComputerCondition Fine = new("1.0.0", SiteCondition.LowDiskSpace, Now.AddDays(-2), null, 3);
    private static readonly SiteCondition Good = new(Now.AddYears(-1), Fine, true, Now.AddHours(-24));

    [Fact]
    public void A_site_just_within_the_limits_shows_no_warning() => Assert.Empty(Good.FindWarnings(Now));

    [Fact]
    public void Each_limit_has_its_own_warning()
    {
        Assert.Equal([SiteWarnings.LowDiskSpace], With(Fine with { FreeBytes = SiteCondition.LowDiskSpace - 1 }).FindWarnings(Now));
        Assert.Equal([SiteWarnings.NoBackup], With(Fine with { LastBackupAt = Now.AddDays(-2).AddSeconds(-1) }).FindWarnings(Now));
        Assert.Equal([SiteWarnings.NotSynced], (Good with { LastSyncAt = Now.AddHours(-24).AddSeconds(-1) }).FindWarnings(Now));
        Assert.Equal([SiteWarnings.RecordsDamaged], With(Fine with { BackupProblem = SiteCondition.DamageCode }).FindWarnings(Now));
    }

    [Fact]
    public void The_most_urgent_warning_comes_first() => Assert.Equal(
        [SiteWarnings.RecordsDamaged, SiteWarnings.LowDiskSpace, SiteWarnings.NoBackup, SiteWarnings.NotSynced],
        new SiteCondition(Now.AddYears(-1), new ComputerCondition("1", 5, null, SiteCondition.DamageCode, 0), true, null).FindWarnings(Now));

    [Fact]
    public void What_never_happened_counts_from_the_day_the_site_was_set_up()
    {
        var young = new SiteCondition(Now.AddHours(-23), Fine with { LastBackupAt = null }, true, null);
        Assert.Empty(young.FindWarnings(Now));
        Assert.Equal([SiteWarnings.NotSynced], young.FindWarnings(Now.AddHours(2)));
        Assert.Equal([SiteWarnings.NoBackup, SiteWarnings.NotSynced], young.FindWarnings(Now.AddHours(26)));
    }

    [Fact]
    public void Nobody_is_warned_about_what_is_not_known_or_not_used()
    {
        Assert.Empty((Good with { Computer = null }).FindWarnings(Now));
        Assert.Empty(With(Fine with { FreeBytes = null }).FindWarnings(Now));
        Assert.Empty((Good with { IsConnected = false, LastSyncAt = null }).FindWarnings(Now));

        // One failed night is not yet a reason to worry everyone.
        Assert.Empty(With(Fine with { BackupProblem = "backup.failed" }).FindWarnings(Now));
    }

    [Theory]
    [InlineData(LicenceState.Ending, SiteWarnings.LicenceEnding)]
    [InlineData(LicenceState.Ended, SiteWarnings.LicenceEnded)]
    [InlineData(LicenceState.Missing, SiteWarnings.LicenceMissing)]
    public void A_licence_that_needs_somebody_has_its_own_warning_before_a_late_copy(LicenceState licence, string warning) =>
        Assert.Equal([warning, SiteWarnings.NotSynced], (Good with { Licence = licence, LastSyncAt = null }).FindWarnings(Now));

    [Fact]
    public void At_a_replaced_computer_only_that_matters() => Assert.Equal(
        [SiteWarnings.Replaced], (With(Fine with { FreeBytes = 5 }) with { SyncProblem = "sync.replaced" }).FindWarnings(Now));

    private static SiteCondition With(ComputerCondition computer) => Good with { Computer = computer };
}
