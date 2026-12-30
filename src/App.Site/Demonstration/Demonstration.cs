using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Health;
using Engine.Contracts.Queries;
using Engine.Core.Health;

namespace App.Site.Demonstration;

/// <summary>
/// An invented restaurant to show and to try out. It is in test mode, in a folder of its own, and never touches the data of a real one.
/// </summary>
internal static class Demonstration
{
    /// <summary>How many whole days of sales there are before today. That is enough to compare four weeks with the four before.</summary>
    public const int Days = 56;

    // Written first, so a folder is only ever emptied if the demonstration made it.
    private const string Marker = "this-is-a-demonstration.txt";
    private const string SiteFile = "demonstration.json";

    /// <summary>The folder that is used if nobody names another one.</summary>
    public static string DefaultFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BusinessEngine Demonstration");

    /// <summary>Makes the restaurant and its sales, unless this was already done today.</summary>
    /// <param name="options">Where to make it, and the real time.</param>
    /// <param name="report">Gets a line of text now and then.</param>
    /// <param name="days">How many whole days of sales to make. Tests need fewer.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The restaurant.</returns>
    /// <exception cref="IOException">The folder holds something else, or the program is already running.</exception>
    public static async Task<DemoSite> PrepareAsync(SiteNodeOptions options, Action<string> report, int days = Days, CancellationToken cancel = default)
    {
        var now = options.Time.GetUtcNow();
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Karachi");
        var local = TimeZoneInfo.ConvertTime(now, zone);

        // The day of a restaurant ends at five in the morning.
        var today = DateOnly.FromDateTime(local.AddHours(-5).DateTime);
        var siteFile = Path.Combine(options.DataFolder, SiteFile);
        if (File.Exists(siteFile) && JsonSerializer.Deserialize<DemoSite>(await File.ReadAllTextAsync(siteFile, cancel).ConfigureAwait(false)) is { } known && known.Today == today)
            return known;

        MakeEmpty(options.DataFolder);
        report($"Making an invented restaurant with {days} days of sales...");
        var clock = new DemoClock(Noon(today.AddDays(-days)).AddHours(-2));
        var past = await PlayPastAsync(options with { Address = "http://127.0.0.1:0", Time = clock }, report, clock, today, days, local.Offset, cancel).ConfigureAwait(false);

        // From here on, everything is as safe as in a real restaurant, and the last night gets its backup.
        var quick = TimeSpan.FromMilliseconds(100);
        var node = await SiteNode.StartAsync(
            options with { Address = "http://127.0.0.1:0", Time = clock, BackupTimes = new() { Pause = quick }, HealthTimes = new() { Pause = quick } }, cancel).ConfigureAwait(false);
        await using (node.ConfigureAwait(false))
        {
            past.GoOnWith(node);
            var current = new DemoDay(past, new DemoStory(today), clock, today, local.Offset);
            await current.PlayAsync(now.AddMinutes(-15), cancel).ConfigureAwait(false);
            await current.SeatGuestsAsync(now, cancel).ConfigureAwait(false);

            var site = new DemoSite(past.Business, past.Site, past.Counter, past.Owner.UserId, today);
            await WaitForBackupAsync(node, site, cancel).ConfigureAwait(false);
            await File.WriteAllTextAsync(siteFile, JsonSerializer.Serialize(site), cancel).ConfigureAwait(false);
            return site;
        }

        DateTimeOffset Noon(DateOnly day) => new(day.ToDateTime(new TimeOnly(12, 0)), local.Offset);
    }

    /// <summary>
    /// Plays all days before today. Waiting for the disk after each of about 25,000 steps, and a backup of each night, would take minutes on
    /// some computers. If the power fails meanwhile, everything is made again.
    /// </summary>
    private static async Task<DemoRestaurant> PlayPastAsync(
        SiteNodeOptions options, Action<string> report, DemoClock clock, DateOnly today, int days, TimeSpan offset, CancellationToken cancel)
    {
        DemoRestaurant restaurant;
        var never = TimeSpan.FromDays(1);
        var node = await SiteNode.StartAsync(
            options with { WaitsForDisk = false, BackupTimes = new() { Pause = never }, HealthTimes = new() { Pause = never } }, cancel).ConfigureAwait(false);
        await using (node.ConfigureAwait(false))
        {
            restaurant = new DemoRestaurant(node, clock);
            await restaurant.SetUpAsync(cancel).ConfigureAwait(false);
            var story = new DemoStory(today);
            for (var played = 1; played <= days; played++)
            {
                await new DemoDay(restaurant, story, clock, today.AddDays(played - days - 1), offset).PlayAsync(null, cancel).ConfigureAwait(false);
                if (played % 14 == 0) report($"{played} of {days} days are ready...");
            }
        }

        // Now the disk has to have all of it.
        foreach (var name in Directory.EnumerateFiles(options.DataFolder, "site.db*"))
        {
            using var file = File.OpenHandle(name, FileMode.Open, FileAccess.ReadWrite);
            RandomAccess.FlushToDisk(file);
        }

        return restaurant;
    }

    /// <summary>Lets every browser in that asks. Each one may take payments. A real restaurant approves its devices itself.</summary>
    /// <param name="node">The running program.</param>
    /// <param name="site">The restaurant.</param>
    /// <param name="cancel">Ends it.</param>
    /// <returns>A task that goes on until it is stopped.</returns>
    public static async Task WelcomeDevicesAsync(SiteNode node, DemoSite site, CancellationToken cancel)
    {
        try
        {
            while (true)
            {
                var devices = await node.Queries.AskAsync(new ListDevices(), new QueryContext(site.BusinessId, site.SiteId, site.CounterId, site.OwnerId), cancel).ConfigureAwait(false);
                var next = devices.Count(d => d.StationCode is not null) + 1;
                foreach (var device in devices.Where(d => d.State == DeviceState.Waiting))
                {
                    var context = new CommandContext(Guid.NewGuid(), site.BusinessId, site.SiteId, site.CounterId, site.OwnerId, DateTimeOffset.UtcNow);
                    await node.Engine.ExecuteAsync(new ApproveDevice(device.DeviceId, $"{next++}"), context, cancel).ConfigureAwait(false);
                }

                await Task.Delay(500, cancel).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // The program stops.
        }
    }

    /// <summary>Eight weeks pass in seconds. Without the backup of the last night, the first screen would begin with a warning.</summary>
    private static async Task WaitForBackupAsync(SiteNode node, DemoSite site, CancellationToken cancel)
    {
        var context = new QueryContext(site.BusinessId, site.SiteId, site.CounterId, site.OwnerId);

        // Without a backup, for example on a full disk, the demonstration starts too. Then the warning is right.
        for (var i = 0; i < 100; i++)
        {
            var health = await node.Queries.AskAsync(new ReadHealth(), context, cancel).ConfigureAwait(false);
            if (health.BackupProblem is not null || (node.Backups!.List().Count > 0 && !health.Warnings.Contains(SiteWarnings.NoBackup))) return;
            await Task.Delay(100, cancel).ConfigureAwait(false);
        }
    }

    private static void MakeEmpty(string folder)
    {
        if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
        {
            if (!File.Exists(Path.Combine(folder, Marker)))
                throw new IOException($"The folder {folder} holds something else. Please choose an empty one for the demonstration.");

            // Refused while another program is using it.
            DataFolder.Open(folder).Dispose();
            Directory.Delete(folder, recursive: true);
        }

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, Marker), "Everything in this folder is invented. It is made again when the demonstration starts on another day.\n");
    }
}
