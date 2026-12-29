using App.Release;
using App.Updates.Exchange;
using App.Updates.Programs;

namespace App.Updates.Tests;

/// <summary>One version takes the place of another, or everything is as before.</summary>
public sealed class ExchangeTests : IDisposable
{
    private const string Before = "all records\n";

    private readonly InstalledPrograms _computer = new();

    public ExchangeTests()
    {
        // An open day of a real database is in more than one file.
        File.WriteAllText($"{_computer.DatabaseFile}-wal", "the newest records");
        _computer.Install("1.0.0", "end 10", "run");
    }

    public void Dispose() => _computer.Dispose();

    [Fact]
    public async Task A_version_that_starts_is_used_from_then_on_and_the_one_before_stays_on_the_disk()
    {
        _computer.Install("0.8.0", "run");
        _computer.Install("0.9.0", "run");
        _computer.Programs.Write(new ProgramState("1.0.0") { Previous = "0.9.0", Failed = ["0.9.5"] });
        _computer.Offer("1.1.0", "end 0", "run");
        await RunUntilAsync("1.1.0 start");
        Assert.Equal(["1.0.0 start", "1.1.0 trial", "1.1.0 start", "1.1.0 clean"], _computer.Starts);
        var state = _computer.Programs.Read();
        Assert.Equal(("1.1.0", "1.0.0", null, "0.9.5"), (state.Current, state.Previous, state.Trying, Assert.Single(state.Failed)));
        Assert.Equal(["1.1.0", "1.0.0"], _computer.Programs.ListVersions());

        // The new version changed the records, and that stays. Nothing else is left over.
        Assert.Equal($"{Before}changed by 1.1.0\n", File.ReadAllText(_computer.DatabaseFile));
        Assert.Null(_computer.Updates.Find());
        Assert.False(Directory.Exists(CopyFolder));
    }

    [Theory]
    [InlineData("end 1", "ended with 1")]
    [InlineData("hang", "did not start in time")]
    public async Task A_version_that_does_not_start_goes_back_with_every_record_and_is_not_tried_again(string does, string reason)
    {
        _computer.Offer("1.1.0", does);
        await RunUntilAsync("1.0.0 start", times: 2);
        Assert.Equal(["1.0.0 start", "1.1.0 trial", "1.0.0 start", "1.0.0 clean"], _computer.Starts);
        Assert.Contains($"Version 1.1.0 {reason}. Version 1.0.0 is used again.", _computer.Log);
        AssertRecordsAreAsBefore();
        Assert.Equal(["1.1.0"], _computer.Programs.Read().Failed);

        // Somebody offers it once more.
        _computer.Offer("1.1.0", "end 0", "run");
        Assert.False(await _computer.Exchange().InstallAsync(TestContext.Current.CancellationToken));
        Assert.Contains("did not start on this computer before", _computer.Log[^1], StringComparison.Ordinal);
        Assert.Equal(1, _computer.Starts.Count(s => s == "1.1.0 trial"));
        Assert.Null(_computer.Updates.Find());
    }

    [Fact]
    public async Task After_a_power_cut_in_the_middle_everything_is_as_before_and_the_update_is_tried_again()
    {
        _computer.Offer("1.1.0", "end 0", "run");
        CutPower();

        // The power fails again while the records are put back. Only a part of them is there.
        File.Delete($"{_computer.DatabaseFile}-wal");
        _computer.Exchange().GoBackAfterCut();
        AssertRecordsAreAsBefore();
        Assert.Contains("The computer stopped while version 1.1.0 was tried.", _computer.Log[^1], StringComparison.Ordinal);
        Assert.True(await _computer.Exchange().InstallAsync(TestContext.Current.CancellationToken));
        Assert.Equal(("1.1.0", 0), (_computer.Programs.Read().Current, _computer.Programs.Read().Cuts.Count));
    }

    [Fact]
    public async Task An_update_that_stops_the_computer_each_time_is_given_up()
    {
        _computer.Offer("1.1.0", "end 0");
        for (var i = 0; i < UpdateExchange.MostCuts; i++)
        {
            Assert.Empty(_computer.Programs.Read().Failed);
            CutPower();
            _computer.Exchange().GoBackAfterCut();
            AssertRecordsAreAsBefore();
        }

        Assert.Equal(["1.1.0"], _computer.Programs.Read().Failed);
        Assert.False(await _computer.Exchange().InstallAsync(TestContext.Current.CancellationToken));
        Assert.Empty(_computer.Starts);
    }

    [Fact]
    public async Task The_supervisor_goes_back_before_it_starts_anything()
    {
        _computer.Install("1.0.0", "run");
        CutPower();
        await RunUntilAsync("1.0.0 start");
        AssertRecordsAreAsBefore();
        Assert.StartsWith("The computer stopped while", _computer.Log[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nothing_starts_while_the_records_cannot_be_put_back()
    {
        _computer.Install("1.0.0", "run");
        CutPower();
        using (new FileStream(Path.Combine(_computer.Data, "in-use"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            using var stop = new CancellationTokenSource();
            var work = _computer.Supervise().RunAsync(stop.Token);
            await InstalledPrograms.WaitAsync(() => _computer.Log.Count > 3);
            await stop.CancelAsync();
            await work;
        }

        Assert.Empty(_computer.Starts);
        await RunUntilAsync("1.0.0 start");
        AssertRecordsAreAsBefore();
    }

    [Fact]
    public async Task Switching_the_computer_off_during_the_trial_is_not_the_fault_of_the_version()
    {
        _computer.Offer("1.1.0", "hang");
        using var stop = new CancellationTokenSource();
        var work = _computer.Exchange().InstallAsync(stop.Token);
        await InstalledPrograms.WaitAsync(() => _computer.Starts.Length > 0);

        // Without this note, nobody would know after a power cut that the records have to go back.
        Assert.Equal(("1.0.0", "1.1.0"), (_computer.Programs.Read().Current, _computer.Programs.Read().Trying));
        await stop.CancelAsync();
        Assert.False(await work);
        AssertRecordsAreAsBefore();
        Assert.Empty(_computer.Programs.Read().Failed);
        Assert.NotNull(_computer.Updates.Find());
    }

    [Fact]
    public async Task What_is_not_signed_by_us_is_never_started_and_not_downloaded_again()
    {
        _computer.Offer("1.1.0", "end 0");
        var (package, file) = _computer.Updates.Find()!.Value;
        PackageWriter.CreateKey(Path.Combine(_computer.Data, "stranger.pem"), Path.Combine(_computer.Data, "stranger-public.pem"));
        var forged = PackageWriter.Sign(package.ReadUnchecked(), await File.ReadAllTextAsync(Path.Combine(_computer.Data, "stranger.pem"), TestContext.Current.CancellationToken));
        await File.WriteAllTextAsync(Path.ChangeExtension(file, ".json"), forged.Write(), TestContext.Current.CancellationToken);
        await RunUntilAsync("1.0.0 start", times: 2);
        Assert.Contains("The update is not signed by us.", _computer.Log);
        Assert.Equal(["1.0.0"], _computer.Programs.ListVersions());
        Assert.Equal(["1.1.0"], _computer.Programs.Read().Failed);
        AssertRecordsAreAsBefore();
        Assert.Null(_computer.Updates.Find());
    }

    [Fact]
    public async Task A_damaged_download_may_come_again()
    {
        _computer.Offer("1.1.0", "end 0");
        await File.WriteAllTextAsync(_computer.Updates.Find()!.Value.File, "half of it", TestContext.Current.CancellationToken);
        Assert.False(await _computer.Exchange().InstallAsync(TestContext.Current.CancellationToken));
        Assert.Empty(_computer.Programs.Read().Failed);
        Assert.Null(_computer.Updates.Find());
        _computer.Offer("1.1.0", "end 0");
        Assert.True(await _computer.Exchange().InstallAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_package_without_the_program_is_refused()
    {
        var empty = Directory.CreateDirectory(Path.Combine(_computer.Data, "empty"));
        await File.WriteAllTextAsync(Path.Combine(empty.FullName, "readme.txt"), "Nothing here.", TestContext.Current.CancellationToken);
        PackageWriter.Pack(empty.FullName, "1.1.0", "x64", _computer.PrivateKeyFile, _computer.Updates.Path);
        Assert.False(await _computer.Exchange().InstallAsync(TestContext.Current.CancellationToken));
        Assert.Equal("There is no program in the update.", _computer.Log[^1]);
        Assert.Equal(["1.0.0"], _computer.Programs.ListVersions());
    }

    [Fact]
    public async Task Setup_puts_a_newer_version_in_the_place_of_the_old_one_also_if_it_failed_before()
    {
        _computer.Programs.Write(new ProgramState("1.0.0") { Failed = ["1.1.0", "0.9.0"] });
        _computer.Install("1.1.0", "end 0");
        Assert.True(await _computer.Exchange().UseAsync("1.1.0", TestContext.Current.CancellationToken));
        Assert.Equal(("1.1.0", "0.9.0"), (_computer.Programs.Read().Current, Assert.Single(_computer.Programs.Read().Failed)));
        Assert.Equal(["1.1.0 trial"], _computer.Starts);
        Assert.False(await _computer.Exchange().UseAsync("1.0.0", TestContext.Current.CancellationToken));
        Assert.Contains("is older than 1.1.0", _computer.Log[^1], StringComparison.Ordinal);
        Assert.Equal("1.1.0", _computer.Programs.Read().Current);
    }

    [Fact]
    public async Task Setup_goes_back_too_if_the_new_version_does_not_start()
    {
        _computer.Programs.Write(new ProgramState("1.0.0"));
        _computer.Install("1.1.0", "end 1");
        Assert.False(await _computer.Exchange().UseAsync("1.1.0", TestContext.Current.CancellationToken));
        AssertRecordsAreAsBefore();
    }

    private string CopyFolder => Path.Combine(_computer.Data, "before-update");

    private void AssertRecordsAreAsBefore()
    {
        Assert.Equal((Before, "the newest records"), (File.ReadAllText(_computer.DatabaseFile), File.ReadAllText($"{_computer.DatabaseFile}-wal")));
        Assert.False(File.Exists($"{_computer.DatabaseFile}-shm"));
        Assert.Equal(("1.0.0", null), (_computer.Programs.Read().Current, _computer.Programs.Read().Trying));
        Assert.False(Directory.Exists(CopyFolder));
    }

    /// <summary>The computer stops while the new version changes the records.</summary>
    private void CutPower()
    {
        new RecordsCopy(_computer.Data).Make();
        _computer.Programs.Write(_computer.Programs.Read() with { Trying = "1.1.0" });
        File.WriteAllText(_computer.DatabaseFile, "half changed");
        File.WriteAllText($"{_computer.DatabaseFile}-shm", "something new");
    }

    private async Task RunUntilAsync(string start, int times = 1)
    {
        using var stop = new CancellationTokenSource();
        var work = _computer.Supervise(InstalledPrograms.Fast with { Trial = TimeSpan.FromSeconds(2) }).RunAsync(stop.Token);
        await InstalledPrograms.WaitAsync(() => _computer.Starts.Count(s => s == start) >= times);
        await stop.CancelAsync();
        await work;
    }
}
