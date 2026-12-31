using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Devices;
using Engine.Runtime.Modules;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>What the engine found out before a command or query: the settings, the time, the business day, and who is where.</summary>
/// <param name="Context">What the sender said. Its device and person were checked.</param>
/// <param name="Settings">The latest settings.</param>
/// <param name="Time">The time on the site's own computer.</param>
/// <param name="BusinessDate">The business day that new entries belong to.</param>
/// <param name="Device">The approved device.</param>
/// <param name="Operator">The person. On a display it is the display itself, under its own name.</param>
/// <param name="Modules">The modules that the business has switched on.</param>
public sealed record SiteMoment(
    CommandContext Context, SiteSettings Settings, DateTimeOffset Time, DateOnly BusinessDate, Device Device, StaffMember Operator,
    ActiveModules Modules)
{
    /// <summary>Whether this is the cloud, which keeps some records that no site has.</summary>
    public bool IsOnline { get; init; }

    /// <summary>The date on the wall. After midnight, it is one day later than the business day.</summary>
    public DateOnly CalendarDate => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(Time, Settings.ToBusinessDay().TimeZone).DateTime);

    /// <summary>The business day by the clock. New entries belong to a later one if somebody closed this one already.</summary>
    public DateOnly StartedDate => Settings.ToBusinessDay().DateOf(Time);

    /// <summary>Marks new entries with this moment.</summary>
    public EntryStamp Stamp => new(Time, BusinessDate, Operator.UserId);

    /// <summary>The counter whose invoice numbers are used while somebody takes a payment on a device that has none. Otherwise null.</summary>
    public Device? Counter { get; init; }

    /// <summary>The station's part of the invoice number. Refused on a device that is no station.</summary>
    public string StationCode =>
        (Counter ?? Device).StationCode ?? throw new RefusedException("device.no-station", "This device cannot take payments.");

    /// <summary>Who takes cash now: the drawer of this station, or the person on a device without one. Refused where nobody can take any.</summary>
    public Guid Drawer => Counter is not null ? Operator.UserId : StationCode.Length > 0 ? Device.DeviceId : Guid.Empty;

    /// <summary>Finds everything out, and refuses devices and people that the site does not know.</summary>
    /// <param name="time">The clock.</param>
    /// <param name="modules">The modules of the program.</param>
    /// <param name="isOnline">Whether this is the cloud, where the sign-in was checked and only owners may come in.</param>
    /// <param name="context">Who sent the command, and from where.</param>
    /// <param name="transaction">The transaction of the command.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The moment of this command.</returns>
    public static async Task<SiteMoment> ReadAsync(
        TimeProvider time, ModuleHost modules, bool isOnline, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
            ?? throw new RefusedException("settings.missing", "This site is not set up yet.");
        // Over the internet, there is no device of the site. The sign-in of that browser was checked instead.
        var device = isOnline
            ? new Device(context.DeviceId, "Internet", null, DeviceState.Approved, string.Empty)
            : await transaction.Devices.FindAsync(context.DeviceId, cancel).ConfigureAwait(false);
        if (device is not { State: DeviceState.Approved })
        {
            throw device?.State == DeviceState.Blocked
                ? new RefusedException("device.blocked", "This device was blocked.")
                : new RefusedException("device.not-approved", "A manager has to approve this device first.");
        }

        // Nobody signs in on a display. Whatever person a request names there does not count.
        var person = device.Use == DeviceUse.Display
            ? new StaffMember(device.DeviceId, device.Name, StaffRole.Operator)
            : settings.Staff.FirstOrDefault(s => s.UserId == context.UserId)
            ?? throw new RefusedException("staff.unknown", "This person does not work at the site.");

        if (isOnline && person.Role != StaffRole.Owner) throw new RefusedException("online.owners-only", "Only owners can sign in over the internet.");

        var now = time.GetUtcNow();
        var date = await FindDateAsync(settings, now, transaction, cancel).ConfigureAwait(false);
        return new SiteMoment(context, settings, now, date, device, person, modules.For(settings)) { IsOnline = isOnline };
    }

    /// <summary>Finds out the same for a command that the program sends to itself. Nobody is signed in, so no device and no person is looked up.</summary>
    /// <param name="time">The clock.</param>
    /// <param name="modules">The modules of the program.</param>
    /// <param name="isOnline">Whether this is the cloud.</param>
    /// <param name="context">Which program sent the command.</param>
    /// <param name="transaction">The transaction of the command.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The moment of this command.</returns>
    internal static async Task<SiteMoment> ReadForProgramAsync(
        TimeProvider time, ModuleHost modules, bool isOnline, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var settings = await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false)
            ?? throw new RefusedException("settings.missing", "This site is not set up yet.");
        var now = time.GetUtcNow();
        var date = await FindDateAsync(settings, now, transaction, cancel).ConfigureAwait(false);
        return new SiteMoment(
            context, settings, now, date, new Device(context.DeviceId, "Program", null, DeviceState.Approved, string.Empty),
            new StaffMember(context.UserId, string.Empty, StaffRole.Operator), modules.For(settings))
        { IsOnline = isOnline };
    }

    /// <summary>Finds the business day that something belongs to.</summary>
    /// <param name="settings">When a day starts, and in which time zone.</param>
    /// <param name="now">When it happens.</param>
    /// <param name="transaction">Knows the closed days.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The day, which is always open.</returns>
    public static async Task<DateOnly> FindDateAsync(SiteSettings settings, DateTimeOffset now, IEngineTransaction transaction, CancellationToken cancel)
    {
        var date = settings.ToBusinessDay().DateOf(now);

        // After the closing, everything belongs to the next day, even on the same evening.
        return await transaction.Closings.FindLastDateAsync(cancel).ConfigureAwait(false) is { } closed && date <= closed ? closed.AddDays(1) : date;
    }

    /// <summary>
    /// Reads the sites that this person may look at. Over the internet, those are the ones where they are an owner, and one business can have
    /// different owners for its sites. The computer of a site has nothing of another one.
    /// </summary>
    /// <param name="transaction">Reads the settings of the sites.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The sites with their settings.</returns>
    internal async Task<IReadOnlyList<SettingsOfSite>> ReadSitesAsync(IEngineTransaction transaction, CancellationToken cancel)
    {
        var all = await transaction.Settings.ReadAllSitesAsync(cancel).ConfigureAwait(false);
        return IsOnline ? [.. all.Where(s => s.Settings.IsOwner(Operator.UserId))] : all;
    }

    /// <summary>Refuses what belongs to a part of the engine that this business does not use.</summary>
    /// <param name="part">Its name, from <see cref="EngineParts"/>.</param>
    public void RequirePart(string part)
    {
        if (Settings.PartsOff.Contains(part)) throw new RefusedException("module.off", $"The part '{part}' is switched off.");
    }

    /// <summary>Tells whether the person or the display has a permission.</summary>
    /// <param name="permission">The name of the permission.</param>
    /// <returns>True when it is allowed.</returns>
    public bool Allows(string permission) =>
        Device.Use == DeviceUse.Display
            ? permission == EnginePermissions.Prepare
            : StaffPermissions.Allows(Operator, permission, Modules);

    /// <summary>Refuses a person who has neither of two permissions.</summary>
    /// <param name="permission">The name of the usual one.</param>
    /// <param name="other">Another one that is enough as well, or null.</param>
    public void Require(string permission, string? other)
    {
        if (other is null || !Allows(other)) Require(permission);
    }

    /// <summary>Refuses a person who does not have a permission.</summary>
    /// <param name="permission">The name of the permission.</param>
    public void Require(string permission)
    {
        if (Modules.IsSwitchedOff(permission)) throw new RefusedException("module.off", "The module for this is switched off.");
        if (!Allows(permission)) throw new RefusedException("permission.missing", $"{Operator.Name} is not allowed to do this ({permission}).");
    }
}
