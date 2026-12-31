using System.Diagnostics;
using System.IO.Compression;
using App.Release;
using App.Updates.Exchange;
using App.Updates.Packages;
using App.Updates.Programs;

namespace App.Updates.Tests;

/// <summary>A computer with the launcher, some versions of an invented program, and records.</summary>
internal sealed class InstalledPrograms : IDisposable
{
    private const string Kind = "x64";

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("updates-");

    static InstalledPrograms()
    {
        // The invented versions are small programs that need the .NET of these tests.
        Environment.SetEnvironmentVariable("DOTNET_ROOT", Path.GetDirectoryName(Path.GetFullPath(DotnetProgram.Path)));
    }

    public InstalledPrograms()
    {
        Directory.CreateDirectory(Data);
        File.WriteAllText(DatabaseFile, "all records\n");
        PackageWriter.CreateKey(PrivateKeyFile, PublicKeyFile);
        Programs = new ProgramFolder(Path.Combine(_root.FullName, "Business Engine"));
    }

    public ProgramFolder Programs { get; }

    public string Data => Path.Combine(_root.FullName, "data");

    public string DatabaseFile => Path.Combine(Data, "site.db");

    public UpdateFolder Updates => new(Data);

    public string PrivateKeyFile => Path.Combine(_root.FullName, "private.pem");

    public string PublicKeyFile => Path.Combine(_root.FullName, "public.pem");

    /// <summary>What the supervisor said.</summary>
    public List<string> Log { get; } = [];

    /// <summary>Every start, trial and clean end of a version.</summary>
    public string[] Starts => File.Exists(Path.Combine(Data, "starts.txt")) ? File.ReadAllLines(Path.Combine(Data, "starts.txt")) : [];

    /// <summary>A folder with a version.</summary>
    /// <param name="folder">Where to put it.</param>
    /// <param name="does">What it does at each start: "run", "hang" or "end" with a code.</param>
    public static void Copy(string folder, params string[] does)
    {
        Directory.CreateDirectory(folder);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "..", "..", "Version.Sample", "debug"), "BusinessEngine*"))
            File.Copy(file, Path.Combine(folder, Path.GetFileName(file)), overwrite: true);
        File.WriteAllLines(Path.Combine(folder, "does.txt"), does);
    }

    public void Install(string version, params string[] does) => Copy(Programs.FolderOf(version), does);

    public SiteSupervisor Supervise(SupervisorTimes? times = null, params string[] args) => new(Programs, Exchange(times), ["--data", Data, .. args], times ?? Fast, Log.Add);

    public UpdateExchange Exchange(SupervisorTimes? times = null) =>
        new(Programs, new PackageReader(File.ReadAllText(PublicKeyFile), Kind, ThisProgram.Name), Data, ["--data", Data], (times ?? Fast).Trial, Log.Add);

    /// <summary>An update that is completely downloaded.</summary>
    public void Offer(string version, params string[] does)
    {
        var built = Path.Combine(_root.FullName, $"built-{version}");
        Copy(built, does);
        OfferFolder(version, built);
    }

    public void OfferFolder(string version, string built) => PackageWriter.Pack(built, version, Kind, PrivateKeyFile, Updates.Path, level: CompressionLevel.Fastest);

    public static SupervisorTimes Fast { get; } = new() { FirstPause = TimeSpan.FromMilliseconds(10), LongestPause = TimeSpan.FromMilliseconds(40), Stop = TimeSpan.FromSeconds(5), Trial = TimeSpan.FromSeconds(10) };

    public static async Task WaitAsync(Func<bool> isTrue)
    {
        var clock = Stopwatch.StartNew();
        while (!isTrue())
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(15), "It never happens.");
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    public void Dispose() => _root.Delete(recursive: true);
}
