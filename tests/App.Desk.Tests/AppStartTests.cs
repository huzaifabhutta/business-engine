using App.Desk.Start;

namespace App.Desk.Tests;

/// <summary>What the words behind the name of the program do.</summary>
public sealed class AppStartTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("faults-");

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void Without_any_words_the_app_opens_for_the_site_of_this_computer()
    {
        var start = AppStart.Read([])!;
        Assert.Equal((null, false, "http://127.0.0.1:5080"), (start.OtherComputer, start.HasNoWindow, start.Site.Address));
    }

    [Theory]
    [InlineData("http://192.168.1.10:5080", "https://192.168.1.10:5443")]
    [InlineData("https://192.168.1.10:5443", "https://192.168.1.10:5443")]
    [InlineData("https://main.shop", "https://main.shop")]
    [InlineData("http://127.0.0.1:5080", "http://127.0.0.1:5080")]
    [InlineData("192.168.1.10", null)]
    [InlineData("file:///etc/passwd", null)]
    [InlineData("--until-input-ends", null)]
    public void The_app_can_open_for_a_site_on_another_computer_but_never_without_encryption(string address, string? expected) =>
        Assert.Equal(expected is null ? null : new Uri(expected), AppStart.Read(["--connect", address])?.OtherComputer);

    [Theory]
    [InlineData("--until-input-ends --address http://0.0.0.0:5080", true, false)]
    [InlineData("--restore backup.bak", true, true)]
    [InlineData("--replace --cloud https://cloud.example", true, true)]
    [InlineData("--recover old", true, true)]
    [InlineData("--renew-access Counter", true, true)]
    [InlineData("--demo", false, false)]
    [InlineData("--trial --data D:/Shop", true, false)]
    [InlineData("--data D:/Shop", false, false)]
    public void What_the_launcher_and_support_start_has_no_window(string words, bool hasNoWindow, bool hasReader)
    {
        var start = AppStart.Read(words.Split(' '))!;
        Assert.Equal((hasNoWindow, hasReader), (start.HasNoWindow, start.HasReader));
    }

    [Theory]
    [InlineData("--connect")]
    [InlineData("--connect http://a:1 --data b")]
    [InlineData("--unknown x")]
    [InlineData("--until-input-ends --replace")]
    public void Words_that_nobody_understands_start_nothing(string words) => Assert.Null(AppStart.Read(words.Split(' ')));

    [Fact]
    public void A_fault_of_the_app_is_written_down_for_support()
    {
        var folder = Path.Combine(_folder.FullName, "logs");
        using (var faults = new FaultLog(folder, TimeProvider.System)) faults.Write(new InvalidOperationException("The window broke."));
        Assert.Contains("The window broke.", File.ReadAllText(Assert.Single(Directory.GetFiles(folder))));
    }
}
