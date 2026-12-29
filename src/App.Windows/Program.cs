using System.Diagnostics;
using System.IO;
using System.ServiceProcess;
using System.Windows;
using App.Desk;
using App.Desk.Connection;
using App.Desk.Start;
using App.Site;
using App.Windows.Printing;
using App.Windows.Running;
using App.Windows.Secrets;
using DeskApp = App.Desk.Desk;

namespace App.Windows;

/// <summary>Starts the app, or the site without a window.</summary>
internal static class Program
{
    private const string Name = "BusinessEngine";
    private const string ServiceName = "Business Engine";

    [STAThread]
    private static int Main(string[] args)
    {
        if (AppStart.Read(args) is not { } start)
        {
            TextWindow.Open();
            Console.WriteLine(AppStart.Usage);
            TextWindow.WaitForReader();
            return 2;
        }

        var site = start.Site with { Program = Name, Protection = new WindowsProtection(), Spooler = new WindowsSpooler(), Connectors = ShippedConnectors.All };
        return start.HasNoWindow ? RunWithoutWindow(site) : RunApp(start, site);
    }

    private static int RunWithoutWindow(SiteNodeOptions site)
    {
        // A service has nobody who could read or answer.
        if (!site.IsForOneThing) return SiteProgram.RunAsync(site).GetAwaiter().GetResult();
        TextWindow.Open();
        var result = SiteProgram.RunAsync(site).GetAwaiter().GetResult();
        TextWindow.WaitForReader();
        return result;
    }

    private static int RunApp(AppStart start, SiteNodeOptions site)
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name, site.IsDemonstration ? "app-demonstration" : "app");
        using var only = new OnlyOne(site.IsDemonstration ? $"{Name}.Demonstration" : Name);
        if (!only.IsFirst)
        {
            only.CallFirst();
            return 0;
        }

        using var faults = new FaultLog(Path.Combine(folder, "logs"), TimeProvider.System);
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };

        // Everything that matters is saved by the site, so a fault of the window is written down and people go on.
        app.DispatcherUnhandledException += (_, e) =>
        {
            faults.Write(e.Exception);
            e.Handled = true;
            if (app.MainWindow is { IsLoaded: true }) return;

            // Without a window, nobody could see that it still runs.
            MessageBox.Show(e.Exception.Message, ServiceName, MessageBoxButton.OK, MessageBoxImage.Error);
            app.Shutdown(1);
        };

        // Only from here on does everything that waits come back to the thread of the window.
        app.Startup += (_, _) =>
        {
            var window = CreateWindow(start.OtherComputer, site, folder, faults);
            app.SessionEnding += (_, _) => window.EndAtOnce();
            only.WhenCalled(() => window.Dispatcher.BeginInvoke(() =>
            {
                if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Maximized;
                window.Activate();
            }));
        };
        return app.Run();
    }

    private static MainWindow CreateWindow(Uri? otherComputer, SiteNodeOptions site, string folder, FaultLog faults)
    {
        var own = new OwnSite(site, HasService);
        var desk = new DeskApp(new DeskOptions(otherComputer ?? own.Address, new FileDeskStore(folder, site.Protection))
        {
            Prepare = otherComputer is null ? own.StartAsync : _ => Task.CompletedTask,
            HoldsSite = () => own.IsInside,
            OpenPage = page => Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true })?.Dispose(),
            Failed = faults.Write,
        });
        var window = new MainWindow(desk, async () =>
        {
            await desk.DisposeAsync().ConfigureAwait(true);
            await own.DisposeAsync().ConfigureAwait(true);
        });
        window.Show();
        desk.Start();
        return window;
    }

    private static bool HasService() => ServiceController.GetServices().Any(s => s.ServiceName == ServiceName);
}
