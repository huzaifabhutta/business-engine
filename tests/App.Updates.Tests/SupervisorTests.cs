using App.Updates.Programs;

namespace App.Updates.Tests;

public sealed class SupervisorTests
{
    [Fact]
    public async Task The_current_version_runs_and_ends_cleanly()
    {
        using var computer = new InstalledPrograms();
        computer.Install("1.0.0", "run");
        computer.Install("1.1.0", "run");
        computer.Programs.Write(new ProgramState("1.0.0"));
        using var stop = new CancellationTokenSource();
        var work = computer.Supervise().RunAsync(stop.Token);
        await InstalledPrograms.WaitAsync(() => computer.Starts.Length > 0);
        await stop.CancelAsync();
        await work;
        Assert.Equal(["1.0.0 start", "1.0.0 clean"], computer.Starts);
        Assert.Equal(["Version 1.0.0 was started.", "It was stopped."], computer.Log);
    }

    [Fact]
    public async Task After_a_crash_it_is_started_again_with_longer_and_longer_pauses()
    {
        using var computer = new InstalledPrograms();
        computer.Install("1.0.0", "end 3", "end 3", "end 3", "run");
        using var stop = new CancellationTokenSource();
        var work = computer.Supervise(InstalledPrograms.Fast with { FirstPause = TimeSpan.FromMilliseconds(100), LongestPause = TimeSpan.FromMilliseconds(200) }).RunAsync(stop.Token);
        await InstalledPrograms.WaitAsync(() => computer.Starts.Length == 4);
        await stop.CancelAsync();
        await work;
        Assert.Equal(3, computer.Log.Count(l => l == "Version 1.0.0 ended with 3."));
        Assert.Equal(["Next start in 0.1 s.", "Next start in 0.2 s.", "Next start in 0.2 s."], computer.Log.Where(l => l.StartsWith("Next", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task After_running_well_for_a_while_the_pause_is_short_again()
    {
        using var computer = new InstalledPrograms();
        computer.Install("1.0.0", "end 3", "end 3", "run");
        using var stop = new CancellationTokenSource();
        var work = computer.Supervise(InstalledPrograms.Fast with { Healthy = TimeSpan.Zero }).RunAsync(stop.Token);
        await InstalledPrograms.WaitAsync(() => computer.Starts.Length == 3);
        await stop.CancelAsync();
        await work;
        Assert.Equal(2, computer.Log.Count(l => l == "Next start in 0.01 s."));
    }

    [Fact]
    public async Task What_does_not_end_in_time_is_stopped_by_force()
    {
        using var computer = new InstalledPrograms();
        computer.Install("1.0.0", "hang");
        using var stop = new CancellationTokenSource();
        var work = computer.Supervise(InstalledPrograms.Fast with { Stop = TimeSpan.FromMilliseconds(200) }).RunAsync(stop.Token);
        await InstalledPrograms.WaitAsync(() => computer.Starts.Length > 0);
        await stop.CancelAsync();
        await work.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal("It did not end in time and was stopped by force.", computer.Log[^1]);
    }

    [Fact]
    public async Task It_waits_until_somebody_installs_a_version()
    {
        using var computer = new InstalledPrograms();
        using var stop = new CancellationTokenSource();
        var work = computer.Supervise().RunAsync(stop.Token);
        await InstalledPrograms.WaitAsync(() => computer.Log.Count > 1);
        Assert.Contains("Please run the setup again.", computer.Log[0], StringComparison.Ordinal);
        computer.Install("1.0.0", "run");
        await InstalledPrograms.WaitAsync(() => computer.Starts.Length > 0);
        await stop.CancelAsync();
        await work;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{ broken")]
    [InlineData("{\"current\": \"7.0.0\"}")]
    [InlineData("{\"current\": \"../../elsewhere\"}")]
    public void Without_a_good_note_the_newest_version_is_used(string? note)
    {
        using var computer = new InstalledPrograms();
        foreach (var version in new[] { "1.9.0", "1.10.0", "1.2.0" }) computer.Install(version, "run");
        Directory.CreateDirectory(Path.Combine(computer.Programs.Path, "versions", "2.0.0.unfinished"));
        if (note is not null) File.WriteAllText(Path.Combine(computer.Programs.Path, "versions", "current.json"), note);
        Assert.Equal("1.10.0", computer.Programs.Read().Current);
        Assert.Equal(["1.10.0", "1.9.0", "1.2.0"], computer.Programs.ListVersions());
    }

    [Fact]
    public void The_diary_never_fills_the_disk()
    {
        using var computer = new InstalledPrograms();
        var file = Path.Combine(computer.Data, "logs", "launcher.log");
        var log = new LauncherLog(file, new ManualTime(new DateTimeOffset(2026, 12, 29, 4, 0, 0, TimeSpan.Zero)));
        log.Write("Version 1.0.0 was started.");
        Assert.Equal("2026-12-29T04:00:00Z Version 1.0.0 was started.\n", File.ReadAllText(file));
        File.WriteAllText(file, new string('x', (int)LauncherLog.Largest + 1));
        log.Write("Next.");
        Assert.Equal("2026-12-29T04:00:00Z Next.\n", File.ReadAllText(file));
        Assert.Equal(2, Directory.GetFiles(Path.GetDirectoryName(file)!).Length);
    }
}
