using System.Diagnostics;
using System.Runtime.InteropServices;
using App.Updates.Exchange;
using App.Updates.Packages;
using App.Updates.Programs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace App.Launcher;

/// <summary>
/// What the shortcut and the service of Windows start. It is the same for all versions: it finds the current one, and either opens its app
/// or keeps its system running.
/// </summary>
internal static class Program
{
    private const string Service = "--service";

    private static async Task<int> Main(string[] args)
    {
        var programs = new ProgramFolder(AppContext.BaseDirectory);
        string[] others = [.. args.Where(a => a != Service)];
        if (args.Contains(Service))
        {
            await RunServiceAsync(programs, others).ConfigureAwait(false);
            return SiteExit.Done;
        }

        // The app has a window of its own, and this program is not needed any more.
        var program = programs.ProgramOf(programs.Read().Current);
        using var app = Process.Start(new ProcessStartInfo(program, others) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(program)! });
        return app is null ? SiteExit.Failed : SiteExit.Done;
    }

    private static async Task RunServiceAsync(ProgramFolder programs, string[] args)
    {
        var data = args.SkipWhile(a => a != "--data").Skip(1).FirstOrDefault()
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "BusinessEngine");
        var log = new LauncherLog(Path.Combine(data, "logs", "launcher.log"), TimeProvider.System);
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.AddWindowsService(service => service.ServiceName = "Business Engine");
        var times = new SupervisorTimes();
        var updates = new UpdateExchange(programs, new PackageReader(ReadKey(), RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()), data, args, times.Trial, log.Write);
        builder.Services.AddHostedService(_ => new Supervision(new SiteSupervisor(programs, updates, args, times, log.Write)));
        using var host = builder.Build();
        await host.RunAsync().ConfigureAwait(false);
    }

    /// <summary>The public key for updates, or null if the program was built without one.</summary>
    private static string? ReadKey()
    {
        using var stream = typeof(Program).Assembly.GetManifestResourceStream("update-key.pem");
        if (stream is null) return null;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Begins and ends with the service.</summary>
    private sealed class Supervision(SiteSupervisor supervisor) : BackgroundService
    {
        /// <inheritdoc/>
        protected override Task ExecuteAsync(CancellationToken stoppingToken) => supervisor.RunAsync(stoppingToken);
    }
}
