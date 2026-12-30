using App.Site.Logs;
using Microsoft.Extensions.Logging;

namespace App.Site.Tests.Logs;

public sealed class FaultReaderTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("faults-");

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void The_same_fault_is_counted_and_only_the_newest_time_is_kept()
    {
        Write("2026-12-27-001.log", Line(Now.AddDays(-1), LogLevel.Error, "backup.disk-full"), Line(Now.AddDays(-1).AddHours(1), LogLevel.Error, "backup.disk-full"));
        Write("2026-12-28-001.log", Line(Now, LogLevel.Information, "backup.made"), Line(Now, LogLevel.Warning, "printer.off"), "{\"level\":\"Error\",\"ti");
        Assert.Equal(
            [new(Now, 1, "Warning", "App.Site.Test", "printer.off", null), new(Now.AddDays(-1).AddHours(1), 2, "Error", "App.Site.Test", "backup.disk-full", null)],
            FaultReader.Read(_folder.FullName, Now.AddDays(-7), CancellationToken.None));
    }

    [Fact]
    public void What_is_older_than_the_moment_is_left_out()
    {
        Write("2026-12-20-001.log", Line(Now.AddDays(-8), LogLevel.Error, "old.fault"));
        Write("2026-12-21-001.log", Line(Now.AddDays(-7).AddHours(-1), LogLevel.Error, "same-day.fault"));
        Assert.Empty(FaultReader.Read(_folder.FullName, Now.AddDays(-7), CancellationToken.None));
        Assert.Empty(FaultReader.Read(Path.Combine(_folder.FullName, "nothing"), Now, CancellationToken.None));
    }

    [Fact]
    public void Only_names_of_the_program_come_through_and_never_what_a_message_said()
    {
        Exception problem;
        try
        {
            throw new InvalidOperationException("Bilal Ahmed, 0300 1234567, owes Rs 4,500 and has the PIN 4829");
        }
        catch (InvalidOperationException caught)
        {
            problem = caught;
        }

        Write(
            "2026-12-28-001.log",
            LogLine.Create(Now, LogLevel.Error, "App.Site.Test", "Bilal Ahmed could not pay", new Dictionary<string, object?> { ["Name"] = "Bilal Ahmed", ["Code"] = "Bilal Ahmed" }, problem),
            LogLine.Create(Now, LogLevel.Error, "Bilal Ahmed", "PIN 4829", new Dictionary<string, object?> { ["Code"] = "4829" }, null));
        var faults = FaultReader.Read(_folder.FullName, Now.AddDays(-7), CancellationToken.None);
        Assert.Equal(2, faults.Count);
        Assert.Contains(faults, f => f is { Code: "System.InvalidOperationException", Place: { } place } && place.Contains(nameof(FaultReaderTests), StringComparison.Ordinal));
        Assert.Contains(faults, f => f is { Source: "unknown", Code: "" });
        Assert.DoesNotMatch("Bilal|Ahmed|0300|4829|4,500|pay", string.Join('\n', faults));
    }

    private static string Line(DateTimeOffset at, LogLevel level, string code) =>
        LogLine.Create(at, level, "App.Site.Test", "Something happened", new Dictionary<string, object?> { ["Code"] = code }, null);

    private void Write(string name, params string[] lines) => File.WriteAllLines(Path.Combine(_folder.FullName, name), lines);
}
