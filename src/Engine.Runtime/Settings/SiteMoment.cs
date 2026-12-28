using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>What every command at a site needs to know: the settings, the time, the business day, and who is where.</summary>
/// <param name="Settings">The latest settings.</param>
/// <param name="Time">The time on the site's own computer.</param>
/// <param name="BusinessDate">The business day that new entries belong to.</param>
/// <param name="Station">The device that sent the command.</param>
/// <param name="Operator">The person who sent it.</param>
public sealed record SiteMoment(SiteSettings Settings, DateTimeOffset Time, DateOnly BusinessDate, Station Station, StaffMember Operator)
{
    /// <summary>Marks new entries with this moment.</summary>
    public EntryStamp Stamp => new(Time, BusinessDate, Operator.UserId);

    /// <summary>Finds everything out, and refuses devices and people that the site does not know.</summary>
    /// <param name="time">The clock.</param>
    /// <param name="context">Who sent the command, and from where.</param>
    /// <param name="transaction">The transaction of the command.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The moment of this command.</returns>
    public static async Task<SiteMoment> ReadAsync(
        TimeProvider time, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
            ?? throw new RefusedException("settings.missing", "This site has no settings yet.");
        var station = settings.Stations.FirstOrDefault(s => s.DeviceId == context.DeviceId)
            ?? throw new RefusedException("station.unknown", "This device is not a station of the site.");
        var person = settings.Staff.FirstOrDefault(s => s.UserId == context.UserId)
            ?? throw new RefusedException("staff.unknown", "This person does not work at the site.");

        var now = time.GetUtcNow();
        var date = settings.ToBusinessDay().DateOf(now);

        // After the closing, everything belongs to the next day, even on the same evening.
        if (await transaction.Closings.FindLastDateAsync(cancel).ConfigureAwait(false) is { } closed && date <= closed) date = closed.AddDays(1);
        return new SiteMoment(settings, now, date, station, person);
    }
}
