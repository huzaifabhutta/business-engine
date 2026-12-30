using System.Text.Json;
using App.Site.Practice;
using App.Site.Recovery;
using App.Updates.Programs;
using App.Web.Description;
using App.Web.Json;

namespace App.Site;

/// <summary>
/// The program without a window. It runs the site until somebody stops it, or does the one thing that was asked for, such as restoring a
/// backup. The Windows app uses it too, because it brings the encryption of Windows with it.
/// </summary>
public static class SiteProgram
{
    /// <summary>Does what the options say.</summary>
    /// <param name="options">What was asked for.</param>
    /// <returns>0 if it went well.</returns>
    public static async Task<int> RunAsync(SiteNodeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        try
        {
            if (await DoOneThingAsync(options).ConfigureAwait(false)) return SiteExit.Done;
            if (options.RealFolder is not null)
            {
                // Whatever the program knows, the sandbox reaches neither the cloud nor a tax authority.
                using var input = new StreamReader(Console.OpenStandardInput());
                return await SandboxProgram.RunAsync(options with { Cloud = null, Connectors = [] }, input, Console.Out).ConfigureAwait(false);
            }

            var site = await RunningSite.StartAsync(options, Console.WriteLine, CancellationToken.None).ConfigureAwait(false);
            await using (site.ConfigureAwait(false))
            {
                var stopped = site.WaitForStopAsync();
                if (options.EndsWithInput && await Task.WhenAny(stopped, WaitForInputEndAsync()).ConfigureAwait(false) != stopped) return SiteExit.Done;
                return await stopped.ConfigureAwait(false) ? SiteExit.InstallUpdate : SiteExit.Done;
            }
        }
        catch (IOException problem)
        {
            await Console.Error.WriteLineAsync(problem.Message).ConfigureAwait(false);
            return SiteExit.Failed;
        }
    }

    private static async Task<bool> DoOneThingAsync(SiteNodeOptions options)
    {
        if (options.DescriptionFile is { } file)
        {
            var json = new JsonSerializerOptions(ApiJson.Options) { WriteIndented = true };
            await File.WriteAllTextAsync(file, ApiDescription.Create(SiteNode.DescribeOperations()).ToJsonString(json) + "\n").ConfigureAwait(false);
        }
        else if (options.IsTrial)
        {
            await SiteTrial.RunAsync(options, CancellationToken.None).ConfigureAwait(false);
        }
        else if (options.RestoreFile is { } backup)
        {
            Console.WriteLine(RecoveryWords.Describe(await SiteRestore.RunAsync(options, backup, () => Ask("Recovery key"), CancellationToken.None).ConfigureAwait(false)));
        }
        else if (options.IsReplacement)
        {
            var replacement = new SiteReplacement(options, () => Ask("Code of our support"), Console.WriteLine);
            Console.WriteLine(RecoveryWords.Describe(await replacement.RunAsync(CancellationToken.None).ConfigureAwait(false)));
        }
        else if (options.RecoverySource is { } source)
        {
            Console.WriteLine(RecoveryWords.Describe(await SiteRecovery.RunAsync(options, source, () => Ask("Recovery key"), CancellationToken.None).ConfigureAwait(false)));
        }
        else if (options.AccessStation is { } station)
        {
            Console.WriteLine(RecoveryWords.Describe(await SiteAccess.RunAsync(options, station, CancellationToken.None).ConfigureAwait(false)));
        }

        return options.IsForOneThing;
    }

    private static async Task WaitForInputEndAsync()
    {
        var input = Console.OpenStandardInput();
        await using (input.ConfigureAwait(false)) await input.CopyToAsync(Stream.Null).ConfigureAwait(false);
    }

    private static string? Ask(string what)
    {
        Console.Write($"{what}: ");
        return Console.ReadLine();
    }
}
