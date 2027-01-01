using System.Diagnostics;
using System.IO;
using System.Windows;
using App.Desk;
using App.Desk.Connection;
using App.Desk.Start;
using App.Site;
using App.Updates;
using App.Updates.Programs;
using App.Windows.Printing;
using App.Windows.Running;
using App.Windows.Secrets;
using Microsoft.Win32;
using Screens.Shipped;
using DeskApp = App.Desk.Desk;

namespace App.Windows;

/// <summary>Starts the app, or the site without a window.</summary>
internal static class Program
{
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

        var site = start.Site with { Protection = new WindowsProtection(), Spooler = new WindowsSpooler(), Connectors = ShippedConnectors.All };
        return start.HasNoWindow ? RunWithoutWindow(site, start.HasReader) : RunApp(start, site);
    }

    private static int RunWithoutWindow(SiteNodeOptions site, bool hasReader)
    {
        // Under the launcher, there is nobody who could read or answer.
        if (!hasReader) return SiteProgram.RunAsync(site).GetAwaiter().GetResult();
        TextWindow.Open();
        var result = SiteProgram.RunAsync(site).GetAwaiter().GetResult();
        TextWindow.WaitForReader();
        return result;
    }

    private static int RunApp(AppStart start, SiteNodeOptions site)
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ThisProgram.Name, site.IsDemonstration ? "app-demonstration" : "app");
        string? next;
        using (var only = new OnlyOne(site.IsDemonstration ? $"{ThisProgram.Name}.Demonstration" : ThisProgram.Name))
        {
            if (!only.IsFirst)
            {
                only.CallFirst();
                return 0;
            }

            next = RunWindow(start, site, folder, only);
        }

        // An update was installed. Only now, because the new one would otherwise find this one still open.
        if (next is not null) Process.Start(new ProcessStartInfo(next) { UseShellExecute = false })?.Dispose();
        return 0;
    }

    /// <summary>Shows the window until it is closed.</summary>
    /// <returns>What to start afterwards, or null.</returns>
    private static string? RunWindow(AppStart start, SiteNodeOptions site, string folder, OnlyOne only)
    {
        string? next = null;
        using var faults = new FaultLog(Path.Combine(folder, "logs"), TimeProvider.System);
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };

        // Everything that matters is saved by the site, so a fault of the window is written down and people go on.
        app.DispatcherUnhandledException += (_, e) =>
        {
            faults.Write(e.Exception);
            e.Handled = true;
            if (app.MainWindow is { IsLoaded: true }) return;

            // Without a window, nobody could see that it still runs.
            MessageBox.Show(e.Exception.Message, ThisProgram.Product, MessageBoxButton.OK, MessageBoxImage.Error);
            app.Shutdown(1);
        };

        // Only from here on does everything that waits come back to the thread of the window.
        app.Startup += (_, _) =>
        {
            var window = CreateWindow(start.OtherComputer, site, folder, faults, launcher => next = launcher);
            app.SessionEnding += (_, _) => window.EndAtOnce();
            only.WhenCalled(() => window.Dispatcher.BeginInvoke(window.Bring));
        };
        app.Run();
        return next;
    }

    private static MainWindow CreateWindow(Uri? otherComputer, SiteNodeOptions site, string folder, FaultLog faults, Action<string> startNext)
    {
        MainWindow? window = null;
        var programs = otherComputer is null && !site.IsDemonstration ? ProgramFolder.Around(AppContext.BaseDirectory) : null;
        var own = new OwnSite(site, new SiteService(ThisProgram.Product));
        var desk = new DeskApp(new DeskOptions(otherComputer ?? own.Address, new FileDeskStore(folder, site.Protection))
        {
            Prepare = otherComputer is null ? own.StartAsync : _ => Task.CompletedTask,
            Control = otherComputer is null ? own : null,
            IsOutdated = () => programs?.IsOutdated(ProgramVersion.Current) == true,
            StartAgain = () =>
            {
                startNext(programs!.Launcher);
                window!.Close();
            },
            HoldsSite = () => own.IsInside,
            OpenPage = page => Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true })?.Dispose(),
            Failed = faults.Write,
            ReadFaults = faults.Read,
            SaveFile = AskAndSave,
            ChooseFile = AskForBackup,
            Hide = otherComputer is null ? () => window!.Hide() : null,
            Businesses = ShippedScreens.All,
        });
        ServerIcon? icon = null;
        window = new MainWindow(desk, async () =>
        {
            icon?.Dispose();
            await desk.DisposeAsync().ConfigureAwait(true);
            await own.DisposeAsync().ConfigureAwait(true);
        });
        window.Show();
        if (desk.Sign is { } sign) icon = new ServerIcon(desk, sign, window.Bring);
        desk.Start();
        return window;
    }

    /// <summary>Asks for a backup, for example on a USB drive.</summary>
    private static string? AskForBackup()
    {
        var question = new OpenFileDialog { DefaultExt = ".engine", Filter = "*.engine|*.engine" };
        return question.ShowDialog() == true ? question.FileName : null;
    }

    /// <summary>Asks where to save a text.</summary>
    private static string? AskAndSave(string name, string text)
    {
        var question = new SaveFileDialog { FileName = name, DefaultExt = ".txt", Filter = "*.txt|*.txt", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) };
        if (question.ShowDialog() != true) return null;
        File.WriteAllText(question.FileName, text);
        return question.FileName;
    }
}
