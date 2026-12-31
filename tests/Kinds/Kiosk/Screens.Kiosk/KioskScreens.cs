using App.Desk;
using App.Screens;
using Engine.Contracts.Security;
using Modules.Kiosk;

namespace Screens.Kiosk;

/// <summary>A kiosk needs no screens of its own. It sells with those that every business has.</summary>
public sealed class KioskScreens : DeskBusiness
{
    /// <inheritdoc/>
    public override string ModuleName => KioskModule.ModuleName;

    /// <inheritdoc/>
    public override IReadOnlyDictionary<string, ScreenWord> Words { get; } =
        ScreenWords.Of(BusinessPages.Find([(KioskModule.ModuleName, typeof(KioskModule).Assembly)]).Single());

    internal override IDeskPlaces Open(Desk desk, SiteInfo site, StaffInfo person) => new NoPlaces();

    private sealed class NoPlaces : IDeskPlaces
    {
        public IReadOnlyList<DeskPage> Pages => [];

        public IReadOnlyList<string> HiddenReports => [];

        public Task RefreshAsync(string? type) => Task.CompletedTask;

        public string? PlaceOf(IReadOnlyDictionary<string, string>? attributes) => null;

        public Task PayAsync(Guid orderId) => Task.CompletedTask;
    }
}
