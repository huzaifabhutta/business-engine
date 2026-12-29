using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using App.Updates.Programs;

namespace App.Updates.Tests;

/// <summary>The launcher itself, started as Windows and people start it.</summary>
public sealed class LauncherTests
{
    [Fact]
    public async Task Opened_by_a_person_it_starts_the_app_of_the_current_version_and_ends()
    {
        using var computer = new InstalledPrograms();
        computer.Install("1.0.0", "end 0");
        computer.Install("1.1.0", "end 0");
        computer.Programs.Write(new ProgramState("1.0.0"));
        using var launcher = Launch(computer, "--data", computer.Data);
        await launcher.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, launcher.ExitCode);
        await InstalledPrograms.WaitAsync(() => computer.Starts.Length > 0);
        Assert.Equal(["1.0.0 start"], computer.Starts);
    }

    [Theory]
    [InlineData("end 0", 0, "1.1.0")]
    [InlineData("end 1", 1, "1.0.0")]
    public async Task Setup_asks_it_to_use_a_version_and_hears_whether_that_worked(string does, int code, string current)
    {
        using var computer = new InstalledPrograms();
        computer.Install("1.0.0", "run");
        foreach (var version in new[] { "1.0.0", "1.1.0" })
        {
            // The first installation has nothing to try, and only writes down which version is used.
            if (version == "1.1.0") computer.Install(version, does);
            using var launcher = Launch(computer, "--use", version, "--data", computer.Data);
            await launcher.WaitForExitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(version == "1.0.0" ? 0 : code, launcher.ExitCode);
        }

        Assert.Equal(current, computer.Programs.Read().Current);
        Assert.Equal(["1.1.0 trial"], computer.Starts);
        Assert.True(File.Exists(Path.Combine(computer.Programs.Path, "versions", "current.json")));
    }

    [Fact]
    public async Task The_real_system_runs_under_the_launcher_and_ends_with_it_even_if_that_is_killed()
    {
        using var computer = new InstalledPrograms();
        File.Delete(computer.DatabaseFile);
        var folder = computer.Programs.FolderOf("1.0.0");
        CopyReal(folder);
        var address = $"http://127.0.0.1:{FindFreePort()}";
        using var launcher = Launch(computer, "--service", "--data", computer.Data, "--address", address);
        using var http = new HttpClient { BaseAddress = new Uri(address) };
        try
        {
            await WaitForAnswerAsync(http, true);
        }
        finally
        {
            // Killed, not asked to stop. Nothing of the test may stay behind either.
            launcher.Kill();
        }

        await WaitForAnswerAsync(http, false);
        Assert.Contains("Version 1.0.0 was started.", await File.ReadAllTextAsync(Path.Combine(computer.Data, "logs", "launcher.log"), TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_real_system_arrives_as_an_update_tries_its_start_and_takes_over()
    {
        using var computer = new InstalledPrograms();
        File.Delete(computer.DatabaseFile);
        computer.Install("1.0.0", "end 10");
        var built = Path.Combine(computer.Data, "built");
        CopyReal(built);
        computer.OfferFolder("1.1.0", built);
        var address = $"http://127.0.0.1:{FindFreePort()}";
        using var stop = new CancellationTokenSource();
        var work = computer.Supervise(null, "--address", address).RunAsync(stop.Token);
        using var http = new HttpClient { BaseAddress = new Uri(address) };
        try
        {
            await WaitForAnswerAsync(http, true);
        }
        finally
        {
            await stop.CancelAsync();
            await work;
        }

        await WaitForAnswerAsync(http, false);
        Assert.Equal(("1.1.0", "1.0.0"), (computer.Programs.Read().Current, computer.Programs.Read().Previous));
        Assert.Equal("It was stopped.", computer.Log[^1]);
    }

    private static Process Launch(InstalledPrograms computer, params string[] args)
    {
        Directory.CreateDirectory(computer.Programs.Path);
        foreach (var file in Directory.EnumerateFiles(Sibling("App.Launcher")).Where(f => !File.Exists(Path.Combine(computer.Programs.Path, Path.GetFileName(f)))))
            File.Copy(file, Path.Combine(computer.Programs.Path, Path.GetFileName(file)));
        var name = OperatingSystem.IsWindows() ? "Business Engine.exe" : "Business Engine";
        return Process.Start(new ProcessStartInfo(Path.Combine(computer.Programs.Path, name), args) { UseShellExecute = false })!;
    }

    /// <summary>The system without its window, under the name that the launcher looks for.</summary>
    private static void CopyReal(string folder)
    {
        var source = Sibling("App.Site");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(folder, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        var program = Path.Combine(folder, OperatingSystem.IsWindows() ? "App.Site.exe" : "App.Site");
        File.Move(program, program.Replace("App.Site", "BusinessEngine", StringComparison.Ordinal));
    }

    private static string Sibling(string project) => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", project, "debug"));

    private static async Task WaitForAnswerAsync(HttpClient http, bool wanted)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < TimeSpan.FromSeconds(15))
        {
            try
            {
                using var answer = await http.GetAsync("/v1/health", TestContext.Current.CancellationToken);
                if (wanted) return;
            }
            catch (HttpRequestException) when (!wanted)
            {
                return;
            }
            catch (HttpRequestException)
            {
                // Not yet.
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.Fail(wanted ? "It never answers." : "It never ends.");
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
