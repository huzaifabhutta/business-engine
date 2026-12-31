using System.Security.Cryptography;
using App.DemoKit;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Taxes;
using Engine.Runtime.Settings;
using Modules.Kiosk;

namespace Demo.Kiosk;

/// <summary>A kiosk with one person and no sales. It is only for tests.</summary>
/// <param name="time">The clock of the demonstration.</param>
public sealed class KioskDemonstration(DemoTime time) : IDemoBusiness
{
    private readonly StaffMember _owner = new(Guid.NewGuid(), "Bilal", StaffRole.Owner);
    private readonly DemoSite _site = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, time.Today);
    private DemoProgram? _program;

    /// <inheritdoc/>
    public DemoSite Site => _site with { OwnerId = _owner.UserId };

    /// <inheritdoc/>
    public void Use(DemoProgram program) => _program = program;

    /// <inheritdoc/>
    public Task SetUpAsync(CancellationToken cancel)
    {
        var settings = new SiteSettings
        {
            BusinessName = "Corner Kiosk",
            SiteName = "Demonstration",
            SiteCode = "DEMO",
            Address = "An invented kiosk",
            TimeZone = "Asia/Karachi",
            Language = "en",
            Modules = [KioskModule.ModuleName],
            Authority = new TaxAuthority("DEMO", DiscountBasis.TaxAfterDiscount),
            Mode = OperatingMode.Test,
            TaxRules = [],
            Staff = [_owner],
        };
        var key = new SecretText(Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        return _program!.Engine.ExecuteAsync(
            new SetUpSite(settings, new SecretText(DemoSite.Pin), "Window", key, "1"),
            new CommandContext(Guid.NewGuid(), Site.BusinessId, Site.SiteId, Site.CounterId, _owner.UserId, time.Clock.Now), cancel);
    }

    /// <inheritdoc/>
    public Task PlayDayAsync(DateOnly day, DateTimeOffset? until, CancellationToken cancel) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task ContinueAsync(DateTimeOffset now, CancellationToken cancel) => Task.CompletedTask;
}
